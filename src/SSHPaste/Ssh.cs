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

    Process Start(Route route, params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe"))
        {
            RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8, CreateNoWindow=true
        };
        foreach (var arg in new[]{"-T","-o","BatchMode=yes","-o","ConnectTimeout=8","-o","RemoteCommand=none","-l",route.User,"-p",route.Port.ToString()}.Concat(args))
            info.ArgumentList.Add(arg);
        info.Environment[Pipe.Own] = "1";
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
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        await p.StandardInput.WriteAsync(script.Replace("\r","") + "\n");
        p.StandardInput.Close();
        await p.WaitForExitAsync();
        bool denied = (await error).Contains("Permission denied (");
        if (p.ExitCode == 255 && denied) throw new RemoteFailure(RemoteFailure.Denied);
        if (p.ExitCode != 0) throw new RemoteFailure(p.ExitCode);
        return (await output).TrimEnd('\r','\n');
    }

    public async Task Forward(Route route, string socket, int port, Action ready, CancellationToken ct)
    {
        using var p = Start(route,[..WithoutForwards(),"-v","-N","-o","ExitOnForwardFailure=yes","-o","ServerAliveInterval=15",
            "-o","ServerAliveCountMax=3","-R",$"{socket}:127.0.0.1:{port}",route.Host]);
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
