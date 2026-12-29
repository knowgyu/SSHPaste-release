using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SSHPaste.Core;

namespace SSHPaste;

// 훅을 부른 ssh.exe의 명령에서 접속 대상을 읽는다. 훅 줄에 %n, %r을 넣으면 셸이 그 글자를 명령으로 실행할 수 있다.
internal static class Caller
{
    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(SafeProcessHandle process,int kind,IntPtr buffer,int size,out int needed);
    [DllImport("kernel32.dll")]
    static extern SafeProcessHandle OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(SafeProcessHandle process,int flags,[Out] char[] name,ref int size);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CommandLineToArgvW(string line,out int count);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr memory);

    const int Limited = 0x1000, Basic = 0, CommandLine = 60;

    public static Target? Find()
    {
        int id = Environment.ProcessId;
        for (int depth = 0; depth < 5; depth++)
        {
            using var process = OpenProcess(Limited,false,id);
            if (process.IsInvalid) return null;
            var name = new char[1024];
            int length = name.Length;
            if (!QueryFullProcessImageName(process,0,name,ref length)) return null;
            if (Path.GetFileName(new string(name,0,length)).Equals("ssh.exe",StringComparison.OrdinalIgnoreCase))
            {
                var target = Target.Parse(Arguments(process));
                return target?.Config == null ? target : target with { Config = Path.GetFullPath(target.Config) };
            }
            id = Query(process,Basic,48,p => (int)Marshal.ReadIntPtr(p,40));
        }
        return null;
    }

    static T Query<T>(SafeProcessHandle process,int kind,int size,Func<IntPtr,T> read)
    {
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (NtQueryInformationProcess(process,kind,buffer,size,out _) < 0) throw new IOException();
            return read(buffer);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    static string[] Arguments(SafeProcessHandle process)
    {
        // UNICODE_STRING: 길이(바이트) 2칸 뒤에 포인터
        var line = Query(process,CommandLine,65536+16,p => Marshal.PtrToStringUni(Marshal.ReadIntPtr(p,8),(ushort)Marshal.ReadInt16(p)/2));
        var list = CommandLineToArgvW(line,out int count);
        if (list == 0) return [];
        try
        {
            return [..Enumerable.Range(1,Math.Max(count-1,0)).Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(list,i*IntPtr.Size))!)];
        }
        finally { LocalFree(list); }
    }
}
