param([Parameter(Mandatory=$true)][string]$PreviousSetup,[switch]$Public)
$ErrorActionPreference='Stop'
$previous=(Resolve-Path -LiteralPath $PreviousSetup).Path
Push-Location (Split-Path (Split-Path $PSScriptRoot))
try {
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $stage=(New-Item -ItemType Directory -Path (Join-Path '.build' ('fase2-'+[guid]::NewGuid().ToString('N')))).FullName
    $source=if($Public){'dist\public'}else{'dist'}
    $setup=[Reflection.Assembly]::LoadFile((Resolve-Path "$source\Vitra-Setup-x64.exe").Path)
    $inputStream=$setup.GetManifestResourceStream('Vitra.zip')
    $output=[IO.File]::Create("$stage\Vitra.zip")
    try {$inputStream.CopyTo($output)} finally {$inputStream.Dispose();$output.Dispose()}
    Copy-Item -LiteralPath SoundFlow\bin\Release\Vitra.exe -Destination $stage
    $view=$setup.GetManifestResourceStream('Setup.xaml')
    $output=[IO.File]::Create("$stage\Setup.xaml")
    try {$view.CopyTo($output)} finally {$view.Dispose();$output.Dispose()}
    $options=@('/nologo','/codepage:65001','/platform:x64','/main:PhaseTwo',"/out:$stage\Test.exe",
        "/resource:$stage\Vitra.zip,Vitra.zip","/resource:$stage\Setup.xaml,Setup.xaml",
        "/r:$stage\Vitra.exe","/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll",
        "/r:$fx\WPF\PresentationCore.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll',
        '/r:Microsoft.CSharp.dll','/r:System.IO.Compression.dll')
    if($Public){
        if((Get-FileHash -LiteralPath $previous).Hash -ne '01D22D4F84B021AEB6BAF0B1A11E0B2AB67E1A218563DB7912C068FCC7FC04ED'){throw 'Pacote público 2.0.0 inesperado.'}
        $options+='/define:PUBLIC'
        $cache=New-Item -ItemType Directory -Path "$stage\cache-teste"
        Copy-Item -LiteralPath '.build\vendor\github.zip','.build\vendor\yt-dlp.exe','.build\vendor\yt-LICENSE.txt' -Destination $cache.FullName
        Copy-Item -LiteralPath '.build\vendor\yt-THIRD_PARTY_LICENSES.txt.txt' -Destination "$cache\yt-THIRD_PARTY_LICENSES.txt"
        Copy-Item -LiteralPath $previous -Destination "$stage\Anterior.exe"
        $previous="$stage\Anterior.exe"
        $verify=Start-Process -FilePath $previous -ArgumentList '--verificar' -WindowStyle Hidden -Wait -PassThru
        if($verify.ExitCode){throw 'Falha de verificação do instalador público 2.0.0.'}
        Copy-Item -Path "$stage\verificacao-*\instalados.txt" -Destination "$stage\manifesto-2.txt"
    }
    & "$fx\csc.exe" @options /r:System.Web.Extensions.dll /resource:packaging\Removal.xaml,Removal.xaml SoundFlow\Version.cs packaging\Setup.cs packaging\Removal.cs packaging\RemovalData.cs tests\installer\PhaseTwo.cs
    if($LASTEXITCODE){throw 'Falha ao compilar testes do instalador.'}
    & "$stage\Test.exe" $previous
    if($LASTEXITCODE){throw 'Falha na fase 2.'}
} finally {Pop-Location}
