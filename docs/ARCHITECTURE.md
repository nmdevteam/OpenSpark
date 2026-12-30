# Architecture
- **OpenSpark.Service**: Windows service; owns the SQLite database in ProgramData.
- **OpenSpark.Desktop**: WPF dashboard; manages models in LocalAppData.
- **OpenSpark.Core**: database, IPC protocol, model manager.
- **IPC**: named pipe `OpenSpark.v1`, restricted by Windows access rules.

Inference runs in the desktop app as a llama-server child process on 127.0.0.1. Background AI analysis (Phase 8) will need to revisit this.
