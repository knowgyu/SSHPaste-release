using System.ComponentModel;
using System.IO.Pipes;
using System.Text;
using SSHPaste.Core;

namespace SSHPaste;

internal static class Pipe
{
    // SSHPaste가 띄운 ssh의 훅은 사용자의 접속이 아니다.
    public const string Own = "SSHPASTE_TUNNEL";
    static string Name => "SSHPaste-"+Environment.UserName;
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool WaitNamedPipe(string name,uint timeout);

    public static void Send(string[] args)
    {
        bool notify = args[0] == "notify";
        if (notify && Environment.GetEnvironmentVariable(Own) != null) return;
        try
        {
            if (!WaitNamedPipe(@"\\.\pipe\"+Name,50)) return;
            var line = args[0];
            if (notify)
            {
                if (Caller.Find() is not {} target) return;
                line = string.Join('\t',target.Host,target.User,target.Port,target.Config,target.Command ? "command" : "");
                if (line.Contains('\n')) return;
            }
            using var pipe = new NamedPipeClientStream(".",Name,PipeDirection.Out,PipeOptions.CurrentUserOnly);
            pipe.Connect(0);
            pipe.Write(Encoding.UTF8.GetBytes(line+"\n"));
        }
        catch (Exception) { }
    }

    public static async Task Listen(Action<Route> open,CancellationToken ct,Action? remove = null)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(Name,PipeDirection.In,1,
                    PipeTransmissionMode.Byte,PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(1000);
                var buffer = new byte[2048];
                int count = 0;
                while (count < buffer.Length)
                {
                    var n = await pipe.ReadAsync(buffer.AsMemory(count),deadline.Token);
                    if (n == 0) break;
                    count += n;
                    if (buffer[count-1] == '\n') break;
                }
                var line = Encoding.UTF8.GetString(buffer,0,count).TrimEnd('\n');
                if (line == "uninstall") remove?.Invoke();
                else if (line.Split('\t') is [var host,var user,var port,var config,var command])
                    _ = Resolve(new(host,Given(user),Given(port),Given(config),command != ""),open);
            }
            catch (OperationCanceledException) { }
            // 파이프를 만들지 못하는 동안 쉬지 않고 다시 시도하지 않는다.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(1000,ct).ContinueWith(_ => { },TaskScheduler.Current);
            }
        }
    }

    static string? Given(string s) => s == "" ? null : s;

    static async Task Resolve(Target target,Action<Route> open)
    {
        try { if (await Ssh.Resolve(target) is {} route) open(route); }
        catch (Exception e) when (e is IOException or OperationCanceledException or Win32Exception) { }
    }
}
