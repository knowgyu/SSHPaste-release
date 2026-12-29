# SSHPaste 설치와 업데이트. 관리자 권한을 쓰지 않고, 지우는 것은 임시 폴더뿐이다.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $url = 'https://github.com/knowgyu/SSHPaste-release/releases/latest/download/SSHPaste-win-x64.zip'
    $target = Join-Path $env:USERPROFILE 'SSHPaste'
    $exe = Join-Path $target 'SSHPaste.exe'
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('sshpaste-' + [guid]::NewGuid())
    New-Item -ItemType Directory $temp | Out-Null
    try {
        Write-Host '내려받는 중...'
        $zip = Join-Path $temp 'SSHPaste.zip'
        Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
        Invoke-WebRequest "$url.sha256" -OutFile "$zip.sha256" -UseBasicParsing
        $expected = ((Get-Content "$zip.sha256" -Raw) -split '\s+')[0]
        if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $expected) { throw '받은 파일이 공개된 파일과 다릅니다. 설치하지 않았습니다.' }
        Expand-Archive $zip (Join-Path $temp 'files')

        $session = (Get-Process -Id $PID).SessionId
        $running = @(Get-Process SSHPaste -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session)
        if ($running) {
            Write-Host '실행 중인 SSHPaste를 끄고 새 버전으로 바꿉니다.'
            $running | Stop-Process
            $running | Wait-Process -Timeout 10
        }
        New-Item -ItemType Directory $target -Force | Out-Null
        Copy-Item (Join-Path $temp 'files\SSHPaste\SSHPaste.exe') $exe -Force
        # 탐색기를 거쳐 실행해야 이 창이나 AI 앱을 닫아도 계속 켜져 있다.
        Start-Process explorer.exe "`"$exe`""
        Write-Host "설치 위치: $exe"
        Write-Host '처음이면 "SSH 설정에 접속 알림 훅을 추가할까요?" 창이 뜹니다. [예]를 눌러 주세요.'
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force }
}
