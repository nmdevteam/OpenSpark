# Open Spark
![logo](docs/logo.png)

Publisher: nmdevteam
Windows endpoint security with local, offline AI analysis (in development).

**Current state: Phase 1 foundation only. It does not scan or protect anything yet.**

## Run (Windows, .NET 10 SDK)
    dotnet test OpenSpark.slnx
    dotnet run --project src/OpenSpark.Service    # terminal 1
    dotnet run --project src/OpenSpark.Desktop    # terminal 2

Install as a service (admin PowerShell): `scripts\install.ps1`
