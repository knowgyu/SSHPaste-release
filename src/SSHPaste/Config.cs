using System.Text;
using SSHPaste.Core;

namespace SSHPaste;

internal sealed class Config(string path, string exe)
{
    static readonly UTF8Encoding Utf8 = new(false,true);

    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern uint GetShortPathName(string path,StringBuilder result,int length);

    static string? SafePath(string path)
    {
        static bool Safe(string s) => s.All(c => char.IsLetterOrDigit(c) || @"\/:._-~".Contains(c));
        if (Safe(path)) return path;
        var buffer = new StringBuilder(32768);
        var n = GetShortPathName(path,buffer,buffer.Capacity);
        return n > 0 && n < buffer.Capacity && Safe(buffer.ToString()) ? buffer.ToString() : null;
    }

    // UTF-8이 아닌 파일(CP949 주석 등)은 Latin1로 읽고 써서 바이트를 그대로 지킨다.
    public static (string Text, Encoding Encoding) Read(string path)
    {
        var bytes = File.Exists(path) ? File.ReadAllBytes(path) : [];
        try { return (Utf8.GetString(bytes),Utf8); }
        catch (DecoderFallbackException) { return (Encoding.Latin1.GetString(bytes),Encoding.Latin1); }
    }

    public void Change(bool install)
    {
        var (original,encoding) = Read(path);
        var safe = install ? SafePath(exe) : "";
        if (safe == null) throw new ArgumentException();
        safe = encoding.GetString(Utf8.GetBytes(safe));
        var changed = install ? Hook.Put(original,safe) : Hook.Remove(original);
        if (changed == original) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (install && File.Exists(path))
            File.Copy(path,path+".sshpaste-backup-"+DateTime.Now.ToString("yyyyMMddHHmmssfffffff"));
        string temp = path+"."+Guid.NewGuid();
        File.WriteAllBytes(temp,encoding.GetBytes(changed));
        if (File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }
}
