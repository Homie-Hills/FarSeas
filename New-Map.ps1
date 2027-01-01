#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Game="$env:APPDATA\Vintagestory",
    [string]$Settings="$PSScriptRoot\Server\Procedural.json",
    [string]$OutputDirectory="$PSScriptRoot\Preview\Procedural",
    [Nullable[int]]$Seed
)
$ErrorActionPreference='Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$settingsFile=(Resolve-Path -LiteralPath $Settings).Path
$outputPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$tool=& "$PSScriptRoot\Source\Build.ps1" -Game $Game -ProceduralOnly
dotnet $tool $Game $settingsFile $outputPath "$Seed"
if ($LASTEXITCODE) { throw 'Vanilla survey failed.' }
if ((Get-Content $settingsFile -Raw | ConvertFrom-Json).Mode -eq 'Continental') {
    & "$PSScriptRoot\Source\Build.ps1" -Game $Game -ContinentalOutput "$outputPath\Mods"
    [void][IO.Directory]::CreateDirectory("$outputPath\ModConfig")
    Move-Item -LiteralPath "$outputPath\continental.json" -Destination "$outputPath\ModConfig\continental.json" -Force
}
