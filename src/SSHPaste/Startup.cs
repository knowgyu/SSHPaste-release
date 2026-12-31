namespace SSHPaste;

internal sealed class Startup(string folder,string exe)
{
    readonly string path = Path.Combine(folder,"SSHPaste.lnk");
    const string Marker = "SSHPaste 자동 시작";

    public bool Enabled
    {
        get => File.Exists(path);
        set
        {
            if (!value && !Enabled) return;
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(path);
            if (Enabled && link.Description != Marker) return;
            if (!value) { File.Delete(path); return; }
            link.TargetPath = exe;
            link.Description = Marker;
            link.Save();
        }
    }
}
