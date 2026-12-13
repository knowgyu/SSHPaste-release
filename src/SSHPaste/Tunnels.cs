using SSHPaste.Core;

namespace SSHPaste;

internal sealed class Tunnels(Ssh ssh, Remote remote, Func<string,LocalServer> serve,
    Action<Route,string> status, Action<Route,int> warn, TimeProvider clock) : IDisposable
{
    readonly Dictionary<string,CancellationTokenSource> active = [];
    readonly HashSet<string> blocked = [];

    public void Open(Route route)
    {
        if (active.ContainsKey(route.Key) || blocked.Contains(route.Key)) return;
        var stop = new CancellationTokenSource();
        active.Add(route.Key,stop);
        _ = Maintain(route,stop.Token);
    }

    public void Wake()
    {
        retry.Cancel();
        retry.Dispose();
        retry = new();
    }

    CancellationTokenSource retry = new();

    async Task Maintain(Route route, CancellationToken ct)
    {
        int failures = 0;
        using var local = serve(route.Host);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                status(route,"준비 중");
                var entry = await remote.Prepare(route,local.Token,ct);
                string socket = $"{entry.Home}/.cache/sshpaste/clip-{entry.Ip}.sock";
                await ssh.Forward(route,socket,local.Port,() =>
                {
                    failures = 0;
                    status(route,"연결됨");
                },ct);
            }
            catch (RemoteFailure e) when (e.Code is 14 or 20 or 23 or 10)
            {
                blocked.Add(route.Key);
                status(route,"오류");
                warn(route,e.Code);
                return;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { }
            catch (Exception) { return; }
            if (ct.IsCancellationRequested) return;
            status(route,"재시도 중");
            using var delay = CancellationTokenSource.CreateLinkedTokenSource(ct,retry.Token);
            try { await Task.Delay(TimeSpan.FromSeconds(Route.Delay(failures++)),clock,delay.Token); }
            catch (OperationCanceledException) { failures = 0; }
        }
    }

    public void Dispose()
    {
        foreach (var stop in active.Values) stop.Cancel();
        retry.Cancel();
        ssh.Dispose();
    }
}
