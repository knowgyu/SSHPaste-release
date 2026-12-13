$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'dist'
$stage = Join-Path $out ([guid]::NewGuid().ToString())
$folder = Join-Path $stage 'SSHPaste'
$zip = Join-Path $out 'SSHPaste-win-x64.zip'
dotnet publish "$PSScriptRoot/src/SSHPaste" -o $folder -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None
if ($LASTEXITCODE -or @(Get-ChildItem $folder -File).Count -ne 1) { throw '단일 실행 파일 생성 실패' }
Compress-Archive -LiteralPath $folder -DestinationPath $zip -Force
Remove-Item -LiteralPath $stage -Recurse
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  SSHPaste-win-x64.zip" -Encoding ascii -NoNewline
Write-Output "$hash  $zip"
