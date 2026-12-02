param([switch]$NoRun)
$ErrorActionPreference = "Continue"
Set-Location $PSScriptRoot
dotnet build -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (-not $NoRun) {
    Start-Process (Join-Path $PSScriptRoot "bin\Release\net10.0\RadioDeck.exe")
}