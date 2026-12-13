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

    public void Change(bool install)
    {
        var original = File.Exists(path) ? Utf8.GetString(File.ReadAllBytes(path)) : "";
        var safe = install ? SafePath(exe) : "";
        if (safe == null) return;
        var changed = install ? Hook.Put(original,safe) : Hook.Remove(original);
        if (changed == original) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (install && File.Exists(path))
            File.Copy(path,path+".sshpaste-backup-"+DateTime.Now.ToString("yyyyMMddHHmmssfffffff"));
        string temp = path+"."+Guid.NewGuid();
        File.WriteAllText(temp,changed,Utf8);
        if (File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }
}
