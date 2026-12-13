namespace SSHPaste.Core;

public static class Hook
{
    const string Begin = "# SSHPaste begin", End = "# SSHPaste end";

    public static string Remove(string text)
    {
        int start = text.StartsWith('\ufeff') ? 1 : 0;
        if (!text.AsSpan(start).StartsWith(Begin+"\n") && !text.AsSpan(start).StartsWith(Begin+"\r\n"))
            return text;
        int end = text.IndexOf("\n"+End,start,StringComparison.Ordinal);
        if (end < 0) return text;
        end += End.Length + 1;
        if (end < text.Length && text[end] == '\r') end++;
        if (end < text.Length && text[end++] != '\n') return text;
        return text.Remove(start,end-start);
    }

    public static string Put(string? original,string exe)
    {
        var body = Remove(original ?? "");
        if (body.Contains(Begin) || body.Contains(End) || exe.IndexOfAny(['%','"','\n','\r']) >= 0)
            throw new ArgumentException();
        var nl = body.Contains("\r\n") ? "\r\n" : "\n";
        var command = $"Match final exec \"{exe.Replace('\\','/')} notify %n %r %p\"";
        return body.Insert(body.StartsWith('\ufeff') ? 1 : 0,
            string.Join(nl,Begin,command,"Match all",End,""));
    }

    public static Route? Parse(string[] args)
    {
        static bool Safe(string s) => s.Length is > 0 and <= 255 && s[0] != '-' &&
            s.All(c => char.IsLetterOrDigit(c) || "._-:".Contains(c));
        return args is ["notify",var host,var user,var raw] && Safe(host) && Safe(user) &&
            ushort.TryParse(raw,out var port) && port > 0 ? new(host,user,port) : null;
    }
}
