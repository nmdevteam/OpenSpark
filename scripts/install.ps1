#Requires -RunAsAdministrator
$ErrorActionPreference = "Stop"
$root = "$env:ProgramFiles\OpenSpark"
if (Get-Service OpenSpark -ErrorAction SilentlyContinue) { throw "Already installed. Run uninstall.ps1 first." }
foreach ($part in "Service", "Desktop") {
    dotnet publish "$PSScriptRoot\..\src\OpenSpark.$part" -c Release -r win-x64 --self-contained -o "$root\$part"
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $part" }
}
sc.exe create OpenSpark binPath= "`"$root\Service\OpenSpark.Service.exe`"" start= auto obj= "NT AUTHORITY\LocalService"
if ($LASTEXITCODE -ne 0) { throw "Service creation failed" }
sc.exe failure OpenSpark reset= 86400 actions= restart/60000/restart/300000/none/0
Start-Service OpenSpark
$link = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Open Spark.lnk")
$link.TargetPath = "$root\Desktop\OpenSpark.Desktop.exe"
$link.Save()
