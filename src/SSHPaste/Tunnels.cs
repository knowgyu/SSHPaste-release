using SSHPaste.Core;

namespace SSHPaste;

internal sealed class Tunnels(Ssh ssh, Remote remote, Func<string,LocalServer> serve,
    Action<Route,string> status, Action<Route,int> warn, TimeProvider clock,
    Action<Route>? reconnect = null) : IDisposable
{
    readonly Dictionary<string,CancellationTokenSource> active = [];
    readonly HashSet<(string,int)> warned = [];

    public void Open(Route route)
    {
        // 사용자가 다시 접속했다면 지금은 닿는다는 뜻이니 기다리던 재시도를 바로 한다.
        if (active.ContainsKey(route.Key)) { Wake(); return; }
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

    // 절전 뒤의 통로는 끊긴 것을 45초 동안 모를 수 있어서 새로 연다.
    public void Resume()
    {
        var old = session;
        session = new();
        old.Cancel();
        Wake();
    }

    CancellationTokenSource retry = new(), session = new();

    // 사용자가 다시 접속하면 Open이 새로 시작한다.
    void Stop(Route route, string text)
    {
        if (active.Remove(route.Key,out var stop)) stop.Dispose();
        status(route,text);
    }

    async Task Maintain(Route route, CancellationToken ct)
    {
        int failures = 0;
        using var local = serve(route.Host);
        while (!ct.IsCancellationRequested)
        {
            // 절전에서 깨면 준비 중이던 접속도 버리고 바로 새로 시작한다.
            using var open = CancellationTokenSource.CreateLinkedTokenSource(ct,session.Token);
            try
            {
                status(route,"준비 중");
                var entry = await remote.Prepare(route,local.Token,open.Token);
                string socket = $"{entry.Home}/.cache/sshpaste/clip-{entry.Ip}.sock";
                await ssh.Forward(route,socket,local.Port,() =>
                {
                    failures = 0;
                    status(route,"연결됨");
                    if (entry.Fresh) reconnect?.Invoke(route);
                },open.Token);
            }
            catch (RemoteFailure e) when (e.Code is 14 or 20 or 23 or 10)
            {
                Stop(route,"오류");
                if (warned.Add((route.Key,e.Code))) warn(route,e.Code);
                return;
            }
            catch (RemoteFailure e) when (e.Code == RemoteFailure.Denied)
            {
                Stop(route,"키 인증 필요");
                return;
            }
            // GitHub처럼 셸이 없는 곳이나 닿지 않는 새 주소를 끝없이 두드리지 않는다.
            catch (Exception e) when (!open.IsCancellationRequested && !remote.Load().ContainsKey(route.Key) &&
                (failures >= 5 || e is RemoteFailure { Code: > 0 and not 255 }))
            {
                Stop(route,"연결 안 됨");
                return;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { }
            catch (Exception) { return; }
            if (ct.IsCancellationRequested) return;
            if (open.IsCancellationRequested) { failures = 0; continue; }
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
