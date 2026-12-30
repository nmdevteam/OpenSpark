Set-Location "$PSScriptRoot\.."
& {
    dotnet --version
    dotnet test OpenSpark.slnx
    "TEST EXIT CODE: $LASTEXITCODE"
    dotnet list OpenSpark.slnx package --vulnerable --include-transitive
} *>&1 | Tee-Object -FilePath build.txt
