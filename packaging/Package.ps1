$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$stage=New-Item -ItemType Directory -Path (Join-Path '.build' ('vitra-'+[Guid]::NewGuid().ToString('N')))
$payload=New-Item -ItemType Directory -Path "$stage\app"
$dist=New-Item -ItemType Directory -Force -Path 'dist'
& .\packaging\PrepareTools.ps1
$files=@('SoundFlow\bin\Release\Vitra.exe','SoundFlow\bin\Release\Vitra.exe.config','README.md','LICENCAS.md','TESTES.md')
Copy-Item -LiteralPath $files -Destination $payload.FullName
$tools=New-Item -ItemType Directory -Path "$payload\tools"
foreach($name in @('ffmpeg.exe','ffprobe.exe','yt-dlp.exe','ffmpeg-LICENSE.txt','ffmpeg-README.txt','yt-LICENSE.txt','yt-THIRD_PARTY_LICENSES.txt')){
    Copy-Item -LiteralPath "SoundFlow\bin\Release\tools\$name" -Destination $tools.FullName
}
$options=@('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:Microsoft.CSharp.dll','/r:System.IO.Compression.dll','/win32icon:SoundFlow\Assets\Vitra.ico','/win32manifest:SoundFlow\app.manifest')
& "$fx\csc.exe" @options /define:UNINSTALL "/out:$payload\Desinstalar.exe" packaging\Setup.cs
if ($LASTEXITCODE) { throw 'Falha na compilacao do desinstalador.' }
$zip=Join-Path $stage.FullName 'Vitra.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($payload.FullName,$zip)
& "$fx\csc.exe" @options "/resource:$zip,Vitra.zip" /resource:packaging\Setup.xaml,Setup.xaml "/out:$stage\Vitra-Setup-x64.exe" packaging\Setup.cs
if($LASTEXITCODE) {throw 'Falha na compilacao do instalador.'}
if(Test-Path -LiteralPath '.build\distribuicao-anterior\SoundFlow.exe') {
    Copy-Item -LiteralPath '.build\distribuicao-anterior\SoundFlow.exe' -Destination "$stage\anterior.exe"
    $legacy=New-Item -ItemType Directory -Path "$stage\anterior"
    foreach($name in @('SoundFlow.exe.config','README.md','LICENCAS.md','TESTES.md')) {
        $source=Join-Path '.build\distribuicao-anterior' $name
        if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination $legacy.FullName}
    }
}
$verify=Start-Process -FilePath "$stage\Vitra-Setup-x64.exe" -ArgumentList '--verificar' -Wait -WindowStyle Hidden -PassThru
$extracted=Get-ChildItem -LiteralPath $stage.FullName -Directory | Where-Object Name -Like 'verificacao-*' | Select-Object -First 1
if ($verify.ExitCode) { if($extracted){ Get-Content -LiteralPath "$extracted\erro.txt" }; throw 'Falha na verificacao do instalador.' }
Get-Content -LiteralPath "$extracted\resultado.txt"
foreach ($line in Get-Content -LiteralPath "$extracted\instalados.txt") {
    $file,$digest=$line.Split('|')
    if ((Get-FileHash -LiteralPath (Join-Path $payload.FullName $file)).Hash -ne $digest.Replace('-','')) { throw "Falha na integridade de $file" }
}
Copy-Item -LiteralPath "$stage\Vitra-Setup-x64.exe" -Destination $dist.FullName
Copy-Item -LiteralPath $files -Destination $dist.FullName
$toolDest=New-Item -ItemType Directory -Force -Path "$dist\tools"
foreach($file in Get-ChildItem -LiteralPath $tools.FullName -File) {
    $output=Join-Path $toolDest.FullName $file.Name
    if(!(Test-Path -LiteralPath $output) -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $output).Hash) {
        Copy-Item -LiteralPath $file.FullName -Destination $toolDest.FullName
    }
}
$portable="$stage\Vitra-Portable-x64.zip"
Copy-Item -LiteralPath $zip -Destination $portable
$pack=[IO.Compression.ZipFile]::Open($portable,[IO.Compression.ZipArchiveMode]::Update)
try {
    $pack.GetEntry('Desinstalar.exe').Delete()
    $flag=$pack.CreateEntry('portable.flag')
    $stream=$flag.Open()
    try {$stream.WriteByte(1)}finally{$stream.Dispose()}
}finally{$pack.Dispose()}
Copy-Item -LiteralPath $portable -Destination $dist.FullName
$src = New-Item -ItemType Directory -Path "$stage\fonte"
foreach ($entry in @('SoundFlow','tests','packaging','build.ps1','README.md','README.en.md','LICENSE','LICENCAS.md','TESTES.md','.gitignore')) {
    if ($entry -eq 'SoundFlow') {
        $app = New-Item -ItemType Directory -Path "$src\SoundFlow"
        Get-ChildItem -LiteralPath 'SoundFlow' | Where-Object { $_.Name -notin 'bin','obj' -and $_.Name -notlike '*_wpftmp.csproj' } | Copy-Item -Recurse -Destination $app.FullName
    } else { Copy-Item -LiteralPath $entry -Destination $src.FullName -Recurse }
}
[IO.Compression.ZipFile]::CreateFromDirectory($src.FullName,"$stage\Vitra-fonte.zip")
Copy-Item -LiteralPath "$stage\Vitra-fonte.zip" -Destination $dist.FullName
Get-ChildItem -LiteralPath $dist.FullName -File -Recurse | Where-Object { $_.Name -ne 'SHA256SUMS.txt' } | Sort-Object FullName | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName).Hash + '  ' + $_.FullName.Substring($dist.FullName.Length+1) } | Set-Content -Encoding ASCII -LiteralPath "$dist\SHA256SUMS.txt"
Get-ChildItem -LiteralPath $dist.FullName | Select-Object Name,Length
