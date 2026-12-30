#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path (Split-Path $PSScriptRoot) 'Far Seas Dev'),
    [string]$Game = "$env:APPDATA\Vintagestory",
    [ValidateRange(1024,65535)][int]$Port=42424
)
$ErrorActionPreference = 'Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$server = Join-Path $Game 'VintagestoryServer.exe'
if (!(Test-Path -LiteralPath $server) -or (Get-Item "$Game\Vintagestory.dll").VersionInfo.ProductVersion -ne '1.22.8') {
    throw 'Select a Vintage Story 1.22.8 installation with -Game.'
}
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $Destination) { throw "Choose an unused -Destination. Keeping $Destination intact." }
$settings = Get-Content -LiteralPath "$PSScriptRoot\Server\World.json" -Raw | ConvertFrom-Json
if (!(Test-Path -LiteralPath "$PSScriptRoot\Server\Mods\farseas_1.2.0.zip") -or !(Test-Path -LiteralPath "$PSScriptRoot\Preview\Survey.dll")) { throw 'Use the release kit or run Source\Build.ps1 first.' }
# Validate geography before asking the game to create its own default config.
dotnet "$PSScriptRoot\Preview\Survey.dll"
if ($LASTEXITCODE) { throw 'Preset validation failed.' }
[void](New-Item -ItemType Directory -Path $Destination)
& $server --dataPath $Destination --genconfig | Out-Null
if ($LASTEXITCODE) { throw 'Failed to generate server configuration.' }
function Write-ProfileJson($path,$data) {
    [IO.File]::WriteAllText($path,($data | ConvertTo-Json -Depth 60),[Text.UTF8Encoding]::new($false))
}
$cfgPath = Join-Path $Destination 'serverconfig.json'
$cfg = Get-Content -LiteralPath $cfgPath -Raw | ConvertFrom-Json
$cfg.Ip='127.0.0.1'
$cfg.Port=$Port
$cfg.AdvertiseServer=$false
$cfg.Upnp=$false
$cfg.ServerName='Far Seas Development'
foreach ($key in 'MapSizeX','MapSizeY','MapSizeZ') { $cfg.$key=$settings.$key }
foreach ($prop in $settings.WorldConfig.PSObject.Properties) {
    $cfg.WorldConfig | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value -Force
}
$cfg.WorldConfig.WorldName='Far Seas'
$cfg.WorldConfig.SaveFileLocation=Join-Path $Destination 'Saves\FarSeas.vcdbs'
foreach ($dir in 'Mods','ModConfig','Saves') { [void][IO.Directory]::CreateDirectory("$Destination\$dir") }
Copy-Item -LiteralPath "$PSScriptRoot\Server\Mods\farseas_1.2.0.zip" -Destination "$Destination\Mods"
Copy-Item -LiteralPath "$PSScriptRoot\Server\ModConfig\farseas.json" -Destination "$Destination\ModConfig"
Write-ProfileJson $cfgPath $cfg
$launch = '@echo off' + "`r`n" + 'cd /d "' + $Game + '"' + "`r`n" + '"'+ $server + '" --dataPath "%~dp0."' + "`r`n" + 'pause'
[IO.File]::WriteAllText("$Destination\Start server.cmd",$launch,[Text.Encoding]::Default)
"Created $Destination for 127.0.0.1:$Port. Open Start server.cmd to create the world."
