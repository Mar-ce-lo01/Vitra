# Build the public installer without redistributing third-party executables.
param([switch]$UseLocalTestCache)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $stage=(New-Item -ItemType Directory -Path (Join-Path '.build' ('public-'+[Guid]::NewGuid().ToString('N')))).FullName
    $app=(New-Item -ItemType Directory -Path "$stage\app").FullName
    $out=(New-Item -ItemType Directory -Force -Path 'dist\public').FullName
    Copy-Item -LiteralPath 'SoundFlow\bin\Release\Vitra.exe','SoundFlow\bin\Release\Vitra.exe.config','README.md','TESTES.md' -Destination $app
    & .\packaging\Update.ps1 -AppFolder $app -Output $out -Stage $stage
    $utf=[Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText("$app\LICENCAS.md",((Get-Content LICENCAS.md -Encoding UTF8 -Raw)+"`n"+(Get-Content LICENSE -Raw)),$utf)
    $view=Get-Content packaging\Setup.xaml -Raw -Encoding UTF8
    $view=$view.Replace('Inclui as ferramentas de áudio e vídeo e um atalho no menu Iniciar.', 'Requer internet para baixar as ferramentas de mídia (143 MB).')
    [IO.File]::WriteAllText("$stage\Setup.xaml",$view,$utf)
    $options=@('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:Microsoft.CSharp.dll','/r:System.IO.Compression.dll','/win32icon:SoundFlow\Assets\Vitra.ico','/win32manifest:SoundFlow\app.manifest')
    & "$fx\csc.exe" @options /define:UNINSTALL "/out:$app\Desinstalar.exe" /r:System.Web.Extensions.dll /resource:packaging\Removal.xaml,Removal.xaml SoundFlow\Version.cs packaging\Setup.cs packaging\Removal.cs packaging\RemovalData.cs
    if($LASTEXITCODE){throw 'Uninstaller compilation failed'}
    [IO.Compression.ZipFile]::CreateFromDirectory($app,"$stage\Vitra.zip")
    $setup="Vitra-Setup-x64.exe"
    & "$fx\csc.exe" @options /define:PUBLIC "/resource:$stage\Vitra.zip,Vitra.zip" "/resource:$stage\Setup.xaml,Setup.xaml" "/out:$stage\$setup" /r:System.Web.Extensions.dll /resource:packaging\Removal.xaml,Removal.xaml SoundFlow\Version.cs packaging\Setup.cs packaging\Removal.cs packaging\RemovalData.cs
    if($LASTEXITCODE){throw 'Installer compilation failed'}
    if($UseLocalTestCache){
        $cache=New-Item -ItemType Directory -Path "$stage\cache-teste"
        Copy-Item -LiteralPath '.build\vendor\github.zip','.build\vendor\yt-dlp.exe','.build\vendor\yt-LICENSE.txt' -Destination $cache.FullName
        Copy-Item -LiteralPath '.build\vendor\yt-THIRD_PARTY_LICENSES.txt.txt' -Destination "$cache\yt-THIRD_PARTY_LICENSES.txt"
    }
    $p=Start-Process -FilePath "$stage\$setup" -ArgumentList '--verificar' -Wait -WindowStyle Hidden -PassThru
    if($p.ExitCode){Get-Content "$stage\verificacao-*\erro.txt";throw 'Installer test failed'}
    Get-Content "$stage\verificacao-*\resultado.txt"
    Copy-Item -LiteralPath "$stage\$setup" -Destination $out
    @($setup,'Vitra-Update-x64.zip') | ForEach-Object { (Get-FileHash -LiteralPath "$out\$_").Hash+"  $_" } | Set-Content -LiteralPath "$out\SHA256SUMS.txt" -Encoding ASCII
    Get-Item -LiteralPath "$out\$setup" | Select-Object Name,Length
} finally {Pop-Location}
