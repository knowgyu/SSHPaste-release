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

    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    static (uint Clip, long Time, byte[]? Png) last;

    // Claude Code는 형식과 그림을 잇달아 두 번 묻는다. 큰 그림을 두 번 바꾸지 않게 잠깐 기억한다.
    public static byte[]? Png()
    {
        uint clip = GetClipboardSequenceNumber();
        if (last.Png == null || clip != last.Clip || Environment.TickCount64 - last.Time > 5000)
            last = (clip, Environment.TickCount64, Read());
        return last.Png;
    }

    static readonly byte[] Signature = [137,80,78,71,13,10,26,10];

    static byte[]? Read()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data?.GetData("PNG", false) is MemoryStream png)
            {
                var bytes = png.ToArray();
                if (bytes.AsSpan().StartsWith(Signature)) return bytes;
            }
            // GetData(Bitmap)은 다른 프로그램이 넣은 비트맵(Print Screen 등)에 null을 준다.
            if (Clipboard.GetImage() is { } image) using (image) return Encode(image);
            // 탐색기에서 Ctrl+C한 파일. 여러 개면 무엇을 원하는지 모르니 보내지 않는다.
            return Clipboard.GetFileDropList() is { Count: 1 } files ? FromFile(files[0]!) : null;
        }
        catch { return null; }
    }

    static byte[] Encode(Image image)
    {
        using var output = new MemoryStream();
        image.Save(output, ImageFormat.Png);
        return output.ToArray();
    }

    // 원격이 3초만 기다리므로 사진처럼 큰 그림은 긴 쪽을 줄여서 보낸다.
    const int MaxSide = 2000, MaxBytes = 50 << 20;

    public static byte[]? FromFile(string path)
    {
        try
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif") ||
                new FileInfo(path) is not { Exists: true, Length: <= MaxBytes }) return null;
            var bytes = File.ReadAllBytes(path);
            using var image = Image.FromStream(new MemoryStream(bytes));
            int side = Math.Max(image.Width, image.Height);
            if (side <= MaxSide && bytes.AsSpan().StartsWith(Signature)) return bytes;
            const int orientation = 0x112; // 휴대폰 사진은 눕혀 저장하고 방향을 따로 적는다.
            if (image.PropertyIdList.Contains(orientation))
                image.RotateFlip(BitConverter.ToUInt16(image.GetPropertyItem(orientation)!.Value!) switch
                {
                    2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                    4 => RotateFlipType.Rotate180FlipX, 5 => RotateFlipType.Rotate90FlipX,
                    6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                    8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
                });
            double scale = Math.Min(1, (double)MaxSide / side);
            using var small = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, 0, 0, small.Width, small.Height);
            }
            return Encode(small);
        }
        catch { return null; }
    }

    public static Icon Icon(string name)
    {
        using var stream = typeof(Desktop).Assembly.GetManifestResourceStream($"SSHPaste.Icons.{name}.ico")!;
        return new Icon(stream, SystemInformation.SmallIconSize);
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
