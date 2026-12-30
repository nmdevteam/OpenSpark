# User guide and recovery
- Install: admin PowerShell, `scripts\install.ps1`. Uninstall: `scripts\uninstall.ps1`.
- Data: `%LOCALAPPDATA%\OpenSpark` (models, quarantine, history), `%ProgramData%\OpenSpark` (service log).
- Damaged database: stop the app and service, rename the `.db` file, start again.
- Restore firewall: `netsh advfirewall import <backup.wfw>` as administrator.
- Keep Microsoft Defender on. Open Spark does not replace it.
