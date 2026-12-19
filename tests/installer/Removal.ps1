$ErrorActionPreference='Stop'
Push-Location (Split-Path (Split-Path $PSScriptRoot))
try {
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $stage=(New-Item -ItemType Directory -Path ".build\removal-$([guid]::NewGuid().ToString('N'))").FullName
    $external=New-Item -ItemType Directory -Path "$stage\originais"
    New-Item -ItemType Junction -Path "$stage\atalho" -Target $external.FullName | Out-Null
    $setup=[Reflection.Assembly]::LoadFile((Resolve-Path dist\public\Vitra-Setup-x64.exe).Path)
    $payload=$setup.GetManifestResourceStream('Vitra.zip')
    $out=[IO.File]::Create("$stage\Vitra.zip")
    try {$payload.CopyTo($out)} finally {$payload.Dispose();$out.Dispose()}
    $cache=New-Item -ItemType Directory -Path "$stage\cache-teste"
    Copy-Item -LiteralPath '.build\vendor\github.zip','.build\vendor\yt-dlp.exe','.build\vendor\yt-LICENSE.txt' -Destination $cache.FullName
    Copy-Item -LiteralPath '.build\vendor\yt-THIRD_PARTY_LICENSES.txt.txt' -Destination "$cache\yt-THIRD_PARTY_LICENSES.txt"
    Copy-Item -LiteralPath SoundFlow\bin\Release\Vitra.exe -Destination $stage
    $options=@('/nologo','/codepage:65001','/platform:x64','/define:PUBLIC,UNINSTALL','/main:RemovalTest',
        "/out:$stage\Test.exe","/resource:$stage\Vitra.zip,Vitra.zip",'/resource:packaging\Removal.xaml,Removal.xaml',
        "/r:$stage\Vitra.exe","/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll",
        "/r:$fx\WPF\PresentationCore.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll',
        '/r:Microsoft.CSharp.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll')
    & "$fx\csc.exe" @options SoundFlow\Version.cs packaging\Setup.cs packaging\Removal.cs packaging\RemovalData.cs tests\installer\RemovalTest.cs
    if($LASTEXITCODE){throw 'Falha na compilação do teste de remoção.'}
    & "$stage\Test.exe" run
    if($LASTEXITCODE){throw 'Falha no ensaio de remoção.'}
} finally {Pop-Location}
