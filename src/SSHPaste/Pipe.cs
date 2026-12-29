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
        if (args[0] == "notify" && Environment.GetEnvironmentVariable(Own) != null) return;
        try
        {
            if (!WaitNamedPipe(@"\\.\pipe\"+Name,50)) return;
            using var pipe = new NamedPipeClientStream(".",Name,PipeDirection.Out,PipeOptions.CurrentUserOnly);
            pipe.Connect(0);
            pipe.Write(Encoding.UTF8.GetBytes(string.Join(' ',args)+"\n"));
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
                else if (Hook.Parse(line.Split(' ')) is {} route) open(route);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException) { }
        }
    }
}
