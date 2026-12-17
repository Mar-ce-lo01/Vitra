param([switch]$Test, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$oldFramework=$env:FrameworkPathOverride
try {
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$env:FrameworkPathOverride = $fx
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Path "$PSScriptRoot\.build\temp" -Force).FullName
& "$fx\csc.exe" /nologo /platform:x64 /r:System.Drawing.dll /out:.build\Icon.exe packaging\Icon.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar o gerador de ícones.' }
& .\.build\Icon.exe SoundFlow\Assets\Vitra.ico
if ($LASTEXITCODE) { throw 'Falha ao gerar o ícone.' }
& "$fx\MSBuild.exe" SoundFlow\SoundFlow.csproj /t:Rebuild /nologo /v:minimal /p:Configuration=Release "/p:ReferencePath=$fx\WPF"
if ($LASTEXITCODE) { throw 'Falha na compilação do Vitra.' }
if ($Test -and $Package) { & .\packaging\PrepareTools.ps1 }
if ($Test) { & .\tests\Run.ps1 }
if ($Package) { & .\packaging\Package.ps1 }
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    $env:FrameworkPathOverride=$oldFramework
    Pop-Location
}
