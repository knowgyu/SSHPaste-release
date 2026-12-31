using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using SSHPaste.Core;

namespace SSHPaste;

internal sealed class Ssh : IDisposable
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(SafeFileHandle job, int kind, byte[] info, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    readonly SafeFileHandle job = CreateJobObject(0,null);
    readonly Func<ProcessStartInfo, Process> launch;

    readonly string? config, copy;

    // config: 사용자의 ssh 설정, copy: 포트 포워딩 줄을 뺀 사본을 둘 자리
    public Ssh(Func<ProcessStartInfo, Process>? start = null, string? config = null, string? copy = null)
    {
        (this.config,this.copy) = (config,copy);
        launch = start ?? (info => Process.Start(info)!);
        // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, win-x64, KILL_ON_JOB_CLOSE
        var info = new byte[144];
        BitConverter.GetBytes(0x2000).CopyTo(info,16);
        if (!SetInformationJobObject(job,9,info,info.Length)) throw new Win32Exception();
    }

    static ProcessStartInfo Info() => new(Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe"))
    {
        RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
        StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8, CreateNoWindow=true,
        Environment = { [Pipe.Own] = "1" }
    };

    // 명령에 없던 사용자와 포트를 ssh 설정에서 찾는다. 접속하지 않는다.
    // 사람이 터미널로 들어간 접속이 아니면 null이다. git clone한 서버에까지 클립보드 통로를 열지 않는다.
    public static async Task<Route?> Resolve(Target target)
    {
        if (Route.Create(target.Host,target.User ?? "user",target.Port ?? "22") is not {} route) return null;
        if (target is { User: not null, Port: not null, Command: false }) return route;
        var info = Info();
        if (target.Config != null) foreach (var arg in new[]{"-F",target.Config}) info.ArgumentList.Add(arg);
        if (target.User != null) foreach (var arg in new[]{"-l",target.User}) info.ArgumentList.Add(arg);
        if (target.Port != null) foreach (var arg in new[]{"-p",target.Port}) info.ArgumentList.Add(arg);
        foreach (var arg in new[]{"-G",target.Host}) info.ArgumentList.Add(arg);
        using var p = Process.Start(info)!;
        using var limit = new CancellationTokenSource(5000);
        using var stop = limit.Token.Register(() => Kill(p));
        p.StandardInput.Close();
        var error = p.StandardError.ReadToEndAsync();
        var lines = (await p.StandardOutput.ReadToEndAsync()).Split('\n',StringSplitOptions.TrimEntries);
        await error;
        string Value(string key) => lines.FirstOrDefault(s => s.StartsWith(key+" "))?[(key.Length+1)..] ?? "";
        if (target.Command && !Target.Terminal(Value("requesttty"))) return null;
        return Route.Create(target.Host,Value("user"),Value("port"));
    }

    Process Start(Route route, params string[] args)
    {
        var info = Info();
        foreach (var arg in new[]{"-T","-o","BatchMode=yes","-o","ConnectTimeout=8","-o","RemoteCommand=none",
            // 뒤에서 여는 접속에는 사용자의 키 에이전트나 화면을 빌려주지 않는다.
            "-o","ForwardAgent=no","-o","ForwardX11=no","-o","PermitLocalCommand=no","-l",route.User,"-p",route.Port.ToString()}.Concat(args))
            info.ArgumentList.Add(arg);
        var process = launch(info);
        if (!AssignProcessToJobObject(job,process.SafeHandle))
        {
            if (!process.HasExited) process.Kill();
            process.Dispose();
            throw new Win32Exception();
        }
        return process;
    }

    public async Task<string> Run(Route route, string script, CancellationToken ct)
    {
        using var p = Start(route,"-o","ClearAllForwardings=yes","-o","LogLevel=ERROR",route.Host,"sh -s");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var stop = timeout.Token.Register(() => Kill(p));
        var output = Read(p,p.StandardOutput);
        var error = Read(p,p.StandardError);
        await p.StandardInput.WriteAsync(script.Replace("\r","") + "\n");
        p.StandardInput.Close();
        await p.WaitForExitAsync();
        bool denied = (await error).Contains("Permission denied (");
        if (p.ExitCode == 255 && denied) throw new RemoteFailure(RemoteFailure.Denied);
        if (p.ExitCode != 0) throw new RemoteFailure(p.ExitCode);
        return (await output).TrimEnd('\r','\n');
    }

    // 서버가 끝없이 보내도 메모리를 다 쓰지 않는다.
    const int MaxOutput = 1 << 20;

    static async Task<string> Read(Process p, StreamReader reader)
    {
        var text = new StringBuilder();
        var buffer = new char[4096];
        while (await reader.ReadAsync(buffer) is > 0 and var n)
        {
            if (text.Length + n > MaxOutput) { Kill(p); break; }
            text.Append(buffer,0,n);
        }
        return text.ToString();
    }

    public async Task Forward(Route route, string socket, int port, Action ready, CancellationToken ct)
    {
        using var p = Start(route,[..WithoutForwards(),"-v","-N","-o","ExitOnForwardFailure=yes","-o","ServerAliveInterval=15",
            // 통로 이름에 IPv6 주소의 콜론이 있을 수 있어서 대괄호로 감싼다.
            "-o","ServerAliveCountMax=3","-R",$"[{socket}]:127.0.0.1:{port}",route.Host]);
        using var stop = ct.Register(() => Kill(p));
        p.StandardInput.Close();
        var drain = p.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
        bool blocked = false;
        while (await p.StandardError.ReadLineAsync() is { } line)
        {
            if (line.StartsWith("debug1: remote forward success for") && line.Contains(socket)) ready();
            if (line.Contains("remote port forwarding failed",StringComparison.OrdinalIgnoreCase)) blocked = true;
        }
        await p.WaitForExitAsync();
        await drain;
        if (blocked) throw new RemoteFailure(14);
    }

    string[] WithoutForwards()
    {
        if (config == null || copy == null) return [];
        var (text,encoding) = Config.Read(config);
        var changed = Hook.WithoutForwards(text);
        if (changed == text) return [];
        File.WriteAllBytes(copy,encoding.GetBytes(changed));
        return ["-F",copy];
    }

    static void Kill(Process p)
    {
        try { if (!p.HasExited) p.Kill(); }
        catch (InvalidOperationException) { }
    }

    public void Dispose() => job.Dispose();
}

internal sealed class RemoteFailure(int code) : Exception
{
    public const int Denied = 1000, Unprepared = 30;
    public int Code => code;
}
