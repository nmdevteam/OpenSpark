# Security review (code reading only, not a tested audit)
Publisher: nmdevteam

## Fixed
- Elevated app could run llama-server or YARA from a user-writable folder: now blocked.
- Elevated restore could write to a path taken from a user-writable file: now blocked, asks first, checks the ID.
- Service ran as LocalSystem: installer now uses LocalService.

## Open
- llama-server and YARA binaries are not verified by checksum or signature.
- Another local program could claim the pipe name and show false status.
- Quarantine files, history and alert logs are not protected from the user's own processes.
- Release binaries are not code-signed.
- Dependencies not checked. Run: `dotnet list OpenSpark.slnx package --vulnerable --include-transitive`
- No static analysis or penetration test.
