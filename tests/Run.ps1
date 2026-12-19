param([switch]$UiOnly,[switch]$Online,[switch]$Video,[switch]$Toggle,[switch]$Transport,[switch]$CompileOnly,[switch]$Phase1,[switch]$Phase3,[switch]$Phase5)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$bin = 'SoundFlow\bin\Release'
$test = Join-Path $bin 'Testes.exe'
if($Phase3){$test=Join-Path $bin 'Testes3.exe'}
if($Phase5){$test=Join-Path $bin 'Testes5.exe'}
$win=Join-Path $env:WINDIR 'System32\WinMetadata'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/out:$test" "/r:$bin\Vitra.exe" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Core.dll /r:System.Runtime.dll "/r:$win\Windows.Media.winmd" "/r:$win\Windows.Foundation.winmd" tests\*.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar os testes.' }
if ($CompileOnly) { return }
$mode = if ($UiOnly) {'ui'} elseif ($Online) {'online'} elseif($Video) {'video'} elseif($Toggle){'toggle'} else {'test'}
if($Transport){$mode='transport'}
if($Phase1){$mode=if($Online){'phase1-online'}else{'phase1'}}
if($Phase3){$mode='phase3'}
if($Phase5){$mode='phase5'}
& $test resources
if ($LASTEXITCODE) { throw 'Falha nos recursos WPF.' }
& $test $mode
if ($LASTEXITCODE) { throw 'Falha nos testes.' }
