# Phase 3: Local AI
Setup: download a Windows build from the official llama.cpp releases (github.com/ggml-org/llama.cpp)
and extract all files to `%LOCALAPPDATA%\OpenSpark\llama`.

Done in code: load, unload, ask, 3-minute timeouts, 4096 context, memory readout, per-session key.
Manual checks: real prompt, offline prompt, bad model file.
Open: context setting in UI, cleanup of llama-server if the app crashes, runtime checksum.
