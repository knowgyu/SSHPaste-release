using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SSHPaste.Core;

namespace SSHPaste;

internal static class Desktop
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, [Out] char[] name, int size);

    public static bool Terminal()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == 0 || GetWindowThreadProcessId(hwnd, out var pid) == 0) return false;
            using var p = Process.GetProcessById((int)pid);
            var name = new char[256];
            return Response.Terminal(p.ProcessName, new string(name, 0, GetClassName(hwnd, name, name.Length)));
        }
        catch { return false; }
    }

    public static byte[]? Png()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data?.GetData("PNG", false) is MemoryStream png)
            {
                var bytes = png.ToArray();
                if (bytes.AsSpan().StartsWith(new byte[] {137,80,78,71,13,10,26,10})) return bytes;
            }
            // GetData(Bitmap)은 다른 프로그램이 넣은 비트맵(Print Screen 등)에 null을 준다.
            if (Clipboard.GetImage() is not { } image) return null;
            using (image)
            using (var output = new MemoryStream())
            {
                image.Save(output, ImageFormat.Png);
                return output.ToArray();
            }
        }
        catch { return null; }
    }

    public static void Log(string folder, string host, int size)
    {
        try
        {
            var path = Path.Combine(folder, "sshpaste.log");
            if (File.Exists(path) && new FileInfo(path).Length >= 1048576)
                File.Move(path, path + ".1", true);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O} {host} sent {size}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
