param([string]$AppFolder,[string]$Output,[string]$Stage)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /optimize+ /target:winexe /r:System.Security.dll /r:System.Windows.Forms.dll /win32icon:SoundFlow\Assets\Vitra.ico /win32manifest:SoundFlow\app.manifest "/out:$AppFolder\Vitra.Recovery.exe" SoundFlow\Version.cs SoundFlow\Services\Recovery.cs packaging\RecoveryHost.cs
if($LASTEXITCODE){throw 'Falha ao compilar a recuperação independente.'}
$dir=(New-Item -ItemType Directory "$Stage\update").FullName
$version=[Reflection.AssemblyName]::GetAssemblyName("$AppFolder\Vitra.exe").Version.ToString(3)
$config=(Get-FileHash -LiteralPath "$AppFolder\Vitra.exe.config").Hash
Copy-Item -LiteralPath "$AppFolder\Vitra.exe" -Destination $dir
"Vitra|$version|win-x64|sqlite-1|tools-1|recovery-1|$config" | Set-Content -LiteralPath "$dir\compatibility.txt" -Encoding ASCII
$name='Vitra-Update-x64.zip'
[IO.File]::SetLastWriteTimeUtc("$dir\compatibility.txt",[IO.File]::GetLastWriteTimeUtc("$dir\Vitra.exe"))
[IO.Compression.ZipFile]::CreateFromDirectory($dir,"$Stage\$name")
Copy-Item -LiteralPath "$Stage\$name" -Destination $Output
