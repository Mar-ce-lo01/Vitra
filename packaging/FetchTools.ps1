$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$dir=(New-Item -ItemType Directory -Force .build\vendor).FullName
function Receive-CheckedFile([string]$Url,[string]$Name,[string]$Expected) {
    $out=Join-Path $dir $Name
    if(!(Test-Path -LiteralPath $out) -or (Get-FileHash -LiteralPath $out).Hash -ne $Expected) {
        & curl.exe -fLsS --retry 3 --max-time 1200 -o $out $Url
        if ($LASTEXITCODE) {throw "Falha ao obter $Name"}
    }
    if((Get-FileHash -LiteralPath $out).Hash -ne $Expected){throw "SHA-256 incorreto para $Name"}
    "$Expected  $Name" | Set-Content -Encoding ASCII -LiteralPath "$out.sha256"
}
Receive-CheckedFile 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe' 'yt-dlp.exe' '4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6'
Receive-CheckedFile 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip' 'github.zip' 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'
foreach($name in @('LICENSE','THIRD_PARTY_LICENSES.txt')){
    & curl.exe -fLsS --retry 3 -o "$dir\yt-$name.txt" "https://raw.githubusercontent.com/yt-dlp/yt-dlp/2026.12.12/$name"
    if ($LASTEXITCODE) {throw "Falha ao obter $name"}
}
