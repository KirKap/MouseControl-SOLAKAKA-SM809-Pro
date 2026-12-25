param([switch]$Test,[switch]$Render,[switch]$TrayTest,[switch]$Package)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$refs = @('/r:System.Web.Extensions.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll') + @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { if($_.StartsWith('/')) {$_} else {"/r:$dir\WPF\$_.dll"} }
$files = @(Get-ChildItem -LiteralPath native -Filter '*.cs' | ForEach-Object { $_.FullName })
$opts = @('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64','/resource:src\sm809.jpg,mouse.jpg','/resource:src\top.png,top.png','/resource:src\inner.png,inner.png')
New-Item -ItemType Directory -Path artifacts -Force | Out-Null
if($TrayTest) {
 & "$dir\csc.exe" @opts @refs /target:exe /main:TraySmoke /win32manifest:native\app.manifest /out:artifacts\TraySmoke.exe @files tests\TraySmoke.cs
 if($LASTEXITCODE){exit 1}
 $process = Start-Process -FilePath "$PSScriptRoot\artifacts\TraySmoke.exe" -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput "$PSScriptRoot\artifacts\TraySmoke.log" -RedirectStandardError "$PSScriptRoot\artifacts\TraySmoke.err"
 Get-Content -LiteralPath artifacts\TraySmoke.log,artifacts\TraySmoke.err
 exit $process.ExitCode
}
if($Render) {

 & "$dir\csc.exe" @opts @refs /target:exe /main:Render /out:artifacts\Render.exe @files tests\Render.cs
 if($LASTEXITCODE){exit 1}
 & .\artifacts\Render.exe all
 exit $LASTEXITCODE
}

if($Test) {
 & "$dir\csc.exe" @opts @refs /target:exe /main:Checks /out:artifacts\Checks.exe @files tests\Checks.cs
 if($LASTEXITCODE){exit 1}
 & .\artifacts\Checks.exe
 exit $LASTEXITCODE
}
& "$dir\csc.exe" @refs /nologo /utf8output /platform:x64 /target:exe /out:artifacts\Icon.exe tests\Icon.cs
if($LASTEXITCODE){exit 1}
& .\artifacts\Icon.exe
if($LASTEXITCODE){exit 1}
New-Item -ItemType Directory -Path MouseControl -Force | Out-Null
& "$dir\csc.exe" @opts @refs /target:winexe /main:Program /win32manifest:native\app.manifest /win32icon:artifacts\Mouse.ico /out:MouseControl\MouseControl.exe @files
if($LASTEXITCODE){exit 1}
Get-Item MouseControl\MouseControl.exe | Select-Object FullName,Length
if($Package) {
 $stage = Join-Path $PSScriptRoot 'artifacts\package\MouseControl'
 if(Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
 New-Item -ItemType Directory -Path $stage -Force | Out-Null
 Copy-Item -LiteralPath 'MouseControl\MouseControl.exe' -Destination $stage
 Get-ChildItem -LiteralPath 'MouseControl' -Filter '*.txt' -File | Copy-Item -Destination $stage
 foreach($name in 'README.md','README.en.md','DRIVER-AUDIT.md','LICENSE') { Copy-Item -LiteralPath $name -Destination $stage }
 $zip = Join-Path $PSScriptRoot 'MouseControl-portable.zip'
 if(Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
 Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
 Get-Item -LiteralPath $zip | Select-Object FullName,Length
}

