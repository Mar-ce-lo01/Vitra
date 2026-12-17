$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Set-Location (Split-Path $PSScriptRoot)
$dir=Join-Path $pwd '.build\vendor'
$zip = if(Test-Path -LiteralPath "$dir\github.zip.sha256"){'github.zip'}else{'ffmpeg.zip'}
if(!(Test-Path -LiteralPath "$dir\$zip.sha256") -or !(Test-Path -LiteralPath "$dir\yt-dlp.exe.sha256")) {& .\packaging\FetchTools.ps1; $zip='github.zip'}
foreach ($name in @('yt-dlp.exe',$zip)) {
    $digest=if($name -eq 'yt-dlp.exe'){'4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6'}else{'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'}
    if ((Get-FileHash -LiteralPath "$dir\$name").Hash -ne $digest) {throw "SHA-256 invalido em $name"}
}
$folder=New-Item -ItemType Directory -Force -Path 'SoundFlow\bin\Release\tools'
Copy-Item -LiteralPath "$dir\yt-dlp.exe","$dir\yt-LICENSE.txt" -Destination $folder.FullName
Copy-Item -LiteralPath "$dir\yt-THIRD_PARTY_LICENSES.txt.txt" -Destination "$folder\yt-THIRD_PARTY_LICENSES.txt"
$archive=[IO.Compression.ZipFile]::OpenRead("$dir\$zip")
try {
    foreach($name in @('ffmpeg.exe','ffprobe.exe','LICENSE','README.txt')) {
        $file=$archive.Entries | Where-Object Name -eq $name | Select-Object -First 1
        if (!$file) {throw "Arquivo ausente: $name"}
        $out=if($name.EndsWith('.exe')){$name}elseif($name -eq "LICENSE"){"ffmpeg-LICENSE.txt"}else{"ffmpeg-README.txt"}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($file,(Join-Path $folder.FullName $out),$true)
    }
} finally {$archive.Dispose()}
Get-ChildItem -LiteralPath $folder.FullName -File | Select-Object Name,Length
