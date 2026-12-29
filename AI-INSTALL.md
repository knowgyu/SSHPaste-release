# AI에게 맡기는 SSHPaste 설치

이 문서는 사용자의 Windows PC에서 도는 AI 에이전트(Claude Code 등)가 읽고 따라 하는 설치 순서다. 사용자에게는 사용자가 쓰는 언어로 짧게 말한다.

SSHPaste는 Windows에서 캡처한 이미지를 SSH로 접속한 Linux 서버의 Claude Code에 `Alt+V`로 붙여 넣게 해 주는 트레이 앱이다.

## 지킬 것

- 보안 프로그램, SmartScreen, 회사 정책이 막으면 우회하지 말고 멈춘 뒤 사용자에게 알린다.
- 비밀번호와 키 암호는 묻지도, 대신 입력하지도 않는다. 필요한 명령은 사용자가 자기 터미널에서 직접 실행하게 한다.
- 이미 있는 SSH 키와 `~/.ssh/config` 내용은 덮어쓰거나 지우지 않는다.
- 서버에서 `sudo`를 쓰지 않는다.
- 아래의 `ssh`는 모두 PowerShell에서 Windows 기본 OpenSSH로 실행한다. Git Bash의 `ssh`로는 SSHPaste가 접속을 알아채지 못한다.

## 1. 확인

1. 지금 도는 곳이 Windows인지 확인한다. 서버나 WSL 안이면 멈추고, Windows에서 다시 시켜 달라고 말한다.
2. 사용자가 서버를 말하지 않았으면 `~/.ssh/config`의 `Host` 이름을 보여 주고 어느 서버에서 쓸지 묻는다.
3. 비밀번호 없이 접속되는지 본다. `서버이름`을 바꿔서 실행한다.

   ```powershell
   & "$env:SystemRoot\System32\OpenSSH\ssh.exe" -o BatchMode=yes -o ConnectTimeout=8 서버이름 "echo ok; uname -s; command -v curl python3 perl"
   ```

   - `ok`와 `Linux`가 나오고, `curl`, `python3`, `perl` 중 하나라도 있으면 다음으로 간다.
   - `Host key verification failed`: 사용자가 터미널에서 `ssh 서버이름`을 한 번 실행해 서버 지문을 직접 확인하게 한다.
   - `Permission denied`: 키 접속이 필요하다. 아래 "키 접속 만들기"를 먼저 한다.
   - `ssh.exe`가 없으면 Windows 설정의 "선택적 기능"에서 OpenSSH 클라이언트를 추가해야 한다고 알린다.

## 2. 설치

1. 바뀌는 것을 먼저 알리고 동의를 받는다.
   - 내 PC: `%USERPROFILE%\SSHPaste`에 앱을 설치하고, `~/.ssh/config` 맨 위에 네 줄을 넣고(원본 백업), Windows를 켤 때 자동으로 실행한다.
   - 서버: 앞으로 이 PC에서 키로 접속하는 **모든** Linux 서버의 내 홈 폴더에 `~/.local/bin/xclip`, `~/.claude/keybindings.json`의 `Alt+V` 한 줄, `~/.cache/sshpaste/`가 생긴다.
   - 이미지: Windows Terminal이 맨 앞에 있는 동안에는 그 서버의 내 계정이나 관리자 권한으로 도는 프로그램이 클립보드의 이미지를 가져갈 수 있다. 글자는 나가지 않는다.
2. 설치 스크립트를 읽어 본 뒤 PowerShell에서 실행한다. 이미 설치돼 있으면 새 버전으로 바뀐다.

   ```powershell
   irm https://raw.githubusercontent.com/knowgyu/SSHPaste-release/main/install.ps1 | iex
   ```

3. 처음 설치하면 "SSH 설정에 접속 알림 훅을 추가할까요?" 창이 뜬다. **사용자에게 [예]를 눌러 달라고 하고 기다린다.** 대신 누르지 않는다.

## 3. 확인

1. PC에 훅이 들어갔는지 본다. `# SSHPaste begin`이 보여야 한다.

   ```powershell
   Get-Content "$env:USERPROFILE\.ssh\config" -TotalCount 4
   ```

2. 한 번 접속해서 준비를 시키고, 5초 뒤 결과를 본다.

   ```powershell
   $ssh = "$env:SystemRoot\System32\OpenSSH\ssh.exe"
   & $ssh -o BatchMode=yes 서버이름 "true"; Start-Sleep 5
   & $ssh -o BatchMode=yes 서버이름 'ls -l ~/.local/bin/xclip ~/.cache/sshpaste; bash -lic "command -v xclip" 2>/dev/null'
   ```

   `clip-<주소>.sock`이 있고 마지막 줄이 `/home/.../.local/bin/xclip`이면 준비가 끝났다. 마지막 줄이 다르면 서버의 `PATH`에서 `~/.local/bin`이 앞에 오도록 하는 한 줄을 제안하고, 동의를 받은 뒤 넣는다.
3. 사용자에게 마지막 확인을 부탁한다.
   1. **Windows Terminal**에서 서버에 새로 접속하고 `claude`를 실행한다. tmux를 쓰면 새 세션을 연다.
   2. `Win+Shift+S`로 캡처하고 `Alt+V`를 누른다.
   3. `[Image #1]`이 붙으면 끝이다.

## 안 될 때

트레이의 SSHPaste 아이콘을 오른쪽 클릭하면 서버별 상태가 보인다. 사용자에게 읽어 달라고 한다.

| 상태 | 할 일 |
|---|---|
| 서버가 안 보임 | 훅이 있는지, Windows 기본 `ssh`로 접속했는지 확인한다 |
| 키 인증 필요 | 아래 "키 접속 만들기"를 한다 |
| 연결 안 됨, 재시도 중 | 1단계의 접속 확인을 다시 한다 |
| 오류 | 알림 문구를 확인한다. 서버에 다른 `xclip`이나 `Alt+V` 설정이 있거나, 서버가 SSH 포워딩을 막은 것이다. 남의 설정을 지우지 말고 사용자에게 알린다 |
| 연결됨인데 이미지가 안 붙음 | 클립보드에 그림이 있는지, Windows Terminal을 쓰는지, 서버에 새로 접속했는지 확인한다 |

## 키 접속 만들기

1. `~/.ssh/id_ed25519.pub`이 있으면 그 키를 쓴다. 없으면 사용자가 터미널에서 `ssh-keygen -t ed25519`를 실행하게 한다.
2. 사용자가 터미널에서 아래를 실행하고 서버 비밀번호를 직접 입력하게 한다.

   ```powershell
   Get-Content "$env:USERPROFILE\.ssh\id_ed25519.pub" | ssh 서버이름 "umask 077; mkdir -p ~/.ssh; cat >> ~/.ssh/authorized_keys"
   ```

3. 키에 암호를 걸었으면 Windows의 `ssh-agent`에 등록돼 있어야 한다. 그다음 1단계의 접속 확인을 다시 한다.

## 제거

트레이 메뉴의 **SSHPaste 제거**를 사용자가 누른 뒤 `%USERPROFILE%\SSHPaste` 폴더를 지운다.
