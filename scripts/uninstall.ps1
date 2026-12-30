#Requires -RunAsAdministrator
# User data (models, quarantine, history) is kept.
Stop-Service OpenSpark -ErrorAction SilentlyContinue
sc.exe delete OpenSpark
Remove-Item "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Open Spark.lnk" -ErrorAction SilentlyContinue
Remove-Item "$env:ProgramFiles\OpenSpark" -Recurse -Force -ErrorAction SilentlyContinue
