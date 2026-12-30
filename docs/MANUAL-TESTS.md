# Manual tests (mark Pass or Fail)
1. `scripts\run-checks.ps1`: build succeeds, 16 tests pass.
2. Start service and desktop: Dashboard shows Running; Events lists "Service started".
3. Stop the service, press Refresh: "Service unavailable", no crash.
4. Models: download, Cancel, Download again (resumes), Use selected.
5. Assistant: Load model, ask a question, ask again with internet off, Unload.
6. Scan: clean text file shows NoDetection; folder scan; Watch Downloads; History.
7. Quarantine: with a throwaway copy of the EICAR test file (Defender may remove it first), quarantine and restore.
8. Apps: list apps, Inspect a signed and an unsigned file, Update data.
9. Network: status, rules, connections, DNS. As administrator only: Backup.
10. Threats: Check processes, Startup items.
11. Report: Build, Explain with AI, Save.
12. As administrator: AI load and restore are refused.
13. Installer: `install.ps1`, reboot, service runs; `uninstall.ps1` removes it.
