using System.Text.RegularExpressions;

namespace SSHPaste.Core;

public static class Hook
{
    const string Begin = "# SSHPaste begin", End = "# SSHPaste end";

    public static string Remove(string text)
    {
        // 다른 도구나 사용자가 블록 위에 내용을 더했을 수 있어서 맨 위가 아니어도 찾는다.
        var begin = Regex.Match(text,@"(?<=^|\n|^\ufeff)"+Begin+@"\r?\n");
        if (!begin.Success) return text;
        int start = begin.Index;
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
        // 주소나 사용자 이름(%n, %r)을 넣지 않는다. ssh가 이 줄을 셸로 실행해서 악성 주소가 명령이 될 수 있다.
        var command = $"Match final exec \"{exe.Replace('\\','/')} notify\"";
        return body.Insert(body.StartsWith('\ufeff') ? 1 : 0,
            string.Join(nl,Begin,command,"Match all",End,""));
    }

    // 사용자가 자기 접속에 걸어 둔 포트를 통로가 같이 잡지 않게 한다.
    public static string WithoutForwards(string text) => Regex.Replace(text,
        @"^[ \t]*(LocalForward|RemoteForward|DynamicForward)[ \t=][^\n]*(\n|\z)","",
        RegexOptions.Multiline | RegexOptions.IgnoreCase);
}
