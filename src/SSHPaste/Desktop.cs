using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SSHPaste;

internal static class Desktop
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    public static bool Terminal()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == 0 || GetWindowThreadProcessId(hwnd, out var pid) == 0) return false;
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase);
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
            if (data?.GetData(DataFormats.Bitmap, false) is not Bitmap image) return null;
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
