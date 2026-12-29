namespace SSHPaste.Core;

public static class Response
{
    // PowerShell이나 cmd를 바로 열면 Windows Terminal이 아니라 기본 콘솔 창(ConsoleWindowClass)으로 뜨기도 한다.
    // 이 창은 프로세스 이름이 안에서 도는 셸(pwsh 등)로 나올 수 있어서 창 종류로 알아본다.
    public static bool Terminal(string process, string window) =>
        process.Equals("WindowsTerminal",StringComparison.OrdinalIgnoreCase) || window == "ConsoleWindowClass";

    public static int Status(bool token, bool paused, bool terminal, bool png) =>
        !token ? 403 : paused || !terminal || !png ? 204 : 200;
}
