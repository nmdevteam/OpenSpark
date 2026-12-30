# Phase 4: Antivirus and file security
Engines: Microsoft Defender, ClamAV if installed in Program Files, YARA if `yara64.exe` and `rules.yar`
are in `%LOCALAPPDATA%\OpenSpark\yara`.

Done in code: file and folder scan, Downloads watch, hashes, history, alerts, confirmed quarantine, restore.
Manual checks: clean file, EICAR test file, locked file, quarantine and restore.
Note: Defender real-time protection may remove EICAR before Open Spark scans it. Leave protection on.
Open: monitoring runs in the desktop app only (not yet in the service), quarantine is not encrypted.
