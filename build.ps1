# 빌드: powershell -File build.ps1  (소스는 UTF-8 이라 /codepage:65001 필수)
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$src = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe "/resource:$PSScriptRoot\lang.tsv,lang.tsv" "/win32icon:$PSScriptRoot\icon\huzip.ico" "/out:$PSScriptRoot\HuZip.exe" /optimize+ `
  "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Core.dll" "/r:$fw\System.Xaml.dll" "/r:$fw\System.Windows.Forms.dll" "/r:$fw\System.Drawing.dll" "/r:$fw\Microsoft.VisualBasic.dll" `
  $src
