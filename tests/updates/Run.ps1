param([switch]$Online)
$ErrorActionPreference='Stop'
Push-Location (Split-Path (Split-Path $PSScriptRoot))
try {
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $dir=(New-Item -ItemType Directory -Path (Join-Path '.build' ('update-'+[guid]::NewGuid().ToString('N')))).FullName
    Copy-Item -LiteralPath 'SoundFlow\bin\Release\Vitra.exe' -Destination $dir
    Copy-Item -LiteralPath 'SoundFlow\bin\Release\Vitra.exe.config' -Destination "$dir\Testes.exe.config"
    $app=(New-Item -ItemType Directory "$dir\installed").FullName
    Copy-Item -LiteralPath 'SoundFlow\bin\Release\Vitra.exe','SoundFlow\bin\Release\Vitra.exe.config' -Destination $app
    Copy-Item -Recurse -LiteralPath 'SoundFlow\bin\Release\tools' -Destination $app
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    & .\packaging\Update.ps1 -AppFolder $app -Output $dir -Stage (New-Item -ItemType Directory "$dir\stage").FullName
    foreach($v in @('2.9.0','3.1.0','3.2.0','3.3.0')){
        $vdir=(New-Item -ItemType Directory "$dir\$v").FullName
        "[assembly:System.Reflection.AssemblyVersion(""$v.0"")] class Fixture { static int Main(){return 7;} }" | Set-Content "$vdir\Fixture.cs" -Encoding ASCII
        $platform=if($v -eq '3.3.0'){'x86'}else{'x64'}
        & "$fx\csc.exe" /nologo "/platform:$platform" /target:winexe "/out:$vdir\Vitra.exe" "$vdir\Fixture.cs"
        if($LASTEXITCODE){throw 'Fixture'}
    }
    $opts=@('/nologo','/codepage:65001','/platform:x64',"/out:$dir\Testes.exe","/r:$dir\Vitra.exe",
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",
        '/r:System.Xaml.dll','/r:System.Net.Http.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
    & "$fx\csc.exe" @opts tests\updates\Tests.cs
    if($LASTEXITCODE){throw 'Falha ao compilar testes.'}
    & "$dir\Testes.exe" $Online.IsPresent.ToString()
    if($LASTEXITCODE){throw 'Falha na validação do atualizador.'}
} finally {Pop-Location}
