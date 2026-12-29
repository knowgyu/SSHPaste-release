# SSHPaste

Windows에서 캡처한 이미지를 **SSH로 접속한 Ubuntu 서버의 Claude Code**에 `Alt+V`로 바로 붙여 넣게 해 주는 작은 트레이 도구입니다.

**[⬇ Windows x64 다운로드 (0.1.2)](https://github.com/knowgyu/SSHPaste-release/releases/latest/download/SSHPaste-win-x64.zip)** · [릴리즈 노트와 SHA-256](https://github.com/knowgyu/SSHPaste-release/releases/latest)

```
ssh optimus  →  claude  →  (Win+Shift+S로 캡처)  →  Alt+V  →  [Image #1]
```

평소 접속 방법은 그대로입니다. 새로 배울 명령, 단축키, 설정 화면은 없습니다.

## AI에게 설치 맡기기

**내 Windows PC**에서 도는 Claude Code 같은 AI에게 아래를 그대로 붙여 넣으세요. `서버이름`만 평소 `ssh` 뒤에 쓰는 이름으로 바꾸면 됩니다.

```text
https://raw.githubusercontent.com/knowgyu/SSHPaste-release/main/AI-INSTALL.md 를 읽고, 그 순서대로 이 PC에 SSHPaste를 설치하고 서버이름 에서 되는지 확인해 줘.
```

직접 누를 것은 처음 뜨는 창의 **예**와, 마지막에 캡처해서 `Alt+V`를 눌러 보는 것뿐입니다. 비밀번호로만 접속하는 서버라면 키를 등록할 때 비밀번호를 한 번 직접 입력합니다.

## 직접 설치하기

PowerShell에서 한 줄을 실행하면 내려받아 검사하고 실행까지 합니다. 업데이트도 같은 줄입니다.

```powershell
irm https://raw.githubusercontent.com/knowgyu/SSHPaste-release/main/install.ps1 | iex
```

ZIP으로 설치하려면 다음 순서를 따르세요.

1. ZIP을 개인 폴더(예: `%LOCALAPPDATA%\Programs`)에 풀고 `SSHPaste\SSHPaste.exe`를 실행합니다.
2. 처음 한 번 "SSH 설정에 접속 알림 훅을 추가할까요?"라고 묻습니다. **예**를 누르세요. 트레이에 아이콘이 생기고, 다음부터는 Windows를 켤 때 자동으로 실행됩니다.
3. Windows Terminal에서 평소처럼 `ssh 서버이름`으로 접속하고 `claude`를 실행합니다.
4. 화면을 캡처한 뒤 Claude Code에서 `Alt+V`를 누르면 `[Image #1]`이 붙습니다.

처음 접속한 서버는 준비하는 데 1초 정도 걸립니다. 그 사이에 누른 `Alt+V`는 이미지 없음으로 끝날 수 있으니 한 번 더 눌러 주세요. 그래도 안 되면 서버에서 나갔다가 다시 접속해 보세요. 서버에 `~/.local/bin` 폴더가 없었다면 새로 접속해야 적용되고, tmux는 새 세션을 열어야 합니다.

## 필요한 것

- Windows 10/11 x64, Windows Terminal, Windows에 기본으로 들어 있는 OpenSSH(`ssh.exe`)
- 비밀번호 없이 접속되는 서버: `~/.ssh/config`의 별칭 또는 주소 접속, 키 인증
- 서버: Linux, Claude Code, 그리고 `curl`·`python3`·`perl` 중 하나 (Ubuntu에는 기본으로 있습니다)
- 서버의 SSH 포워딩이 켜져 있어야 합니다. 대부분 기본값으로 켜져 있습니다.

.NET 런타임은 실행 파일에 들어 있어서 따로 설치할 것이 없습니다.

## 어떻게 동작하나요

```mermaid
flowchart LR
    subgraph PC["Windows PC"]
        T["트레이 앱"] --> C["클립보드"]
    end
    subgraph S["Ubuntu 서버"]
        A["Claude Code<br/>Alt+V"] --> X["xclip<br/>(SSHPaste가 넣은 작은 스크립트)"]
    end
    X -- "보이지 않는 SSH 통로" --> T
```

1. `ssh 서버이름`을 실행하면 SSH 설정 맨 위의 훅이 트레이 앱에 "이 서버에 접속함"을 알려 줍니다. 접속 자체는 평소와 똑같습니다.
2. 처음 보는 서버면 트레이 앱이 서버를 준비하고, 화면에 보이지 않는 SSH 통로를 하나 열어 둡니다.
3. Claude Code에서 `Alt+V`를 누르면 Claude Code가 클립보드를 읽으려고 `xclip`을 부릅니다. 서버에 넣어 둔 `xclip`이 통로를 따라 Windows에 이미지를 요청합니다.
4. 트레이 앱은 **Windows Terminal을 보고 있을 때만** 클립보드의 이미지를 PNG로 보냅니다. 글자는 보내지 않습니다.

`Alt+V`를 누른 그 서버가 직접 요청하기 때문에, 탭이 여러 개거나 tmux 안이어도 맞는 서버로 갑니다.

## 무엇이 바뀌나요

**내 PC**
- `~/.ssh/config` 맨 위에 `# SSHPaste begin`과 `# SSHPaste end` 사이 몇 줄이 들어갑니다. 바꾸기 전 원본은 같은 폴더에 백업합니다.
- 시작 프로그램에 바로 가기 하나, `%LOCALAPPDATA%\SSHPaste`에 설정과 로그가 생깁니다.

**서버 (내 홈 폴더 안에서만, 관리자 권한 없이)**

| 위치 | 내용 |
|---|---|
| `~/.local/bin/xclip` | 이미지 요청용 작은 스크립트. 두 번째 줄에 누가 넣었는지 주석이 있습니다. 같은 자리에 다른 파일이 이미 있으면 덮어쓰지 않고 알려 줍니다 |
| `~/.claude/keybindings.json` | `"alt+v": "chat:imagePaste"` 한 줄. 기존 설정은 그대로 둡니다 |
| `~/.cache/sshpaste/` | PC마다 통로 파일과 토큰 하나씩 (나만 읽을 수 있음) |

서버에 계속 떠 있는 프로그램은 없습니다. `xclip`은 `Alt+V`를 누를 때만 실행되고 바로 끝납니다.

## 자주 묻는 질문

<details>
<summary>여러 사람이 같은 계정으로 쓰는 공용 서버에서도 괜찮나요?</summary>

괜찮습니다. 통로 파일 이름에 접속한 PC의 주소가 들어가서, 각자 `Alt+V`를 누르면 자기 PC의 클립보드만 받습니다. tmux에 여러 사람이 붙어 있어도 방금 키를 누른 사람의 PC로 갑니다.

SSHPaste를 쓰지 않는 동료에게는 `Alt+V`가 지금처럼 "이미지 없음"으로 끝날 뿐 다른 변화는 없습니다. 같은 서버에 다른 PC에서 접속할 때는 중간 서버(ProxyJump)를 거치지 않는 직접 접속이어야 구분됩니다.

</details>

<details>
<summary>어떤 이미지가 되나요?</summary>

클립보드에 **그림**이 들어 있으면 됩니다. 캡처 도구, 브라우저의 "이미지 복사", PowerPoint 도형 복사 모두 됩니다. 탐색기에서 이미지 **파일**을 `Ctrl+C`한 경우는 클립보드에 그림이 아니라 파일 경로가 들어가서 아직 지원하지 않습니다.

</details>

<details>
<summary>화면 공유 중이거나 잠깐 끄고 싶어요</summary>

트레이 아이콘을 오른쪽 클릭해 **일시 정지**를 고르세요. 보낼 때마다 뜨는 작은 알림은 **알림 켜기**로 끄고 켭니다.

</details>

<details>
<summary>보안에서 알아둘 점</summary>

- **0.1.1 이하를 쓰고 있다면 꼭 업데이트하세요.** Git에 들어 있는 `ssh`로 악성 저장소 주소를 `git clone`하면 PC에서 명령이 실행될 수 있었습니다. 0.1.2를 한 번 실행하면 SSH 설정의 해당 줄도 고쳐집니다.
- Windows Terminal이 맨 앞에 있는 동안에는, 접속한 서버의 내 계정이나 관리자 권한으로 도는 프로그램이 `Alt+V` 없이도 클립보드의 **이미지**를 요청할 수 있습니다. 글자는 나가지 않고, 이미지를 보낼 때마다 알림이 뜹니다. 믿을 수 없는 서버에서는 **일시 정지**를 쓰세요.
- 키로 접속하는 Linux 서버라면 어디든 자동으로 준비합니다. SSH 접속을 끝내도 앱이 켜져 있는 동안 통로는 유지됩니다.

</details>

<details>
<summary>지원하지 않는 환경</summary>

- 비밀번호를 입력해야 접속되는 서버 (트레이 메뉴에 **키 인증 필요**라고 나옵니다)
- VS Code Remote-SSH, MobaXterm 내장 SSH, Git Bash의 `ssh` (Windows 기본 `ssh`를 써야 합니다)
- 중간 서버(ProxyJump)를 거치는 접속에서 같은 계정을 여러 사람이 쓰는 경우
- 주소로 접속하면서 `-i 키파일`을 따로 지정하는 경우 (기본 키나 `~/.ssh/config`의 키는 됩니다)
- Codex CLI (다음 버전에서 경로 입력 방식으로 지원할 예정입니다)

</details>

<details>
<summary>업데이트와 제거</summary>

- **업데이트:** 위의 PowerShell 한 줄을 다시 실행합니다. ZIP으로 설치했다면 트레이에서 **끝내기**를 누른 뒤 새 ZIP을 같은 폴더에 덮어 풀고 실행합니다.
- **제거:** 트레이 메뉴의 **SSHPaste 제거**를 누릅니다. 내 PC의 SSH 설정을 원래대로 돌리고, 시작 프로그램에서 빼고, SSHPaste를 썼던 서버마다 접속해 내 통로 파일과 토큰을 지웁니다. 그 서버를 쓰는 다른 PC가 없으면 `xclip`과 `Alt+V` 한 줄도 지웁니다. 그때 접속되지 않은 서버에 남은 파일은 해가 없습니다.

</details>

## 직접 빌드하기

.NET SDK 10이 필요합니다.

```powershell
./publish.ps1
```

`dist/SSHPaste-win-x64.zip`과 SHA-256 파일이 생깁니다. 실행 파일에는 코드 서명이 없어서 처음 실행할 때 Windows SmartScreen 경고가 뜰 수 있습니다.
