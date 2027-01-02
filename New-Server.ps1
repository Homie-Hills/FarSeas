#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Procedural')]
param(
    [string]$Destination = (Join-Path (Split-Path $PSScriptRoot) 'Far Seas Dev'),
    [string]$Game = "$env:APPDATA\Vintagestory",
    [ValidateRange(1024,65535)][int]$Port=42424,
    [Parameter(ParameterSetName='Procedural')][Nullable[int]]$Seed,
    [Parameter(ParameterSetName='Procedural')][string]$Settings="$PSScriptRoot\Server\Procedural.json",
    [Parameter(ParameterSetName='Procedural')][string]$CylinderWorldZip,
    [Parameter(ParameterSetName='Legacy',Mandatory)][switch]$LegacyLayout
)
$ErrorActionPreference = 'Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$server = Join-Path $Game 'VintagestoryServer.exe'
if (!(Test-Path -LiteralPath $server) -or (Get-Item "$Game\Vintagestory.dll").VersionInfo.ProductVersion -ne '1.22.8') {
    throw 'Select a Vintage Story 1.22.8 installation with -Game.'
}
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $Destination) { throw "Choose an unused -Destination. Keeping $Destination intact." }
if ($LegacyLayout) {
    $worldFile="$PSScriptRoot\Server\World.json"
    if (!(Test-Path -LiteralPath "$PSScriptRoot\Server\Mods\farseas_1.2.0.zip") -or !(Test-Path -LiteralPath "$PSScriptRoot\Preview\Survey.dll")) { throw 'Use the release kit or run Source\Build.ps1 first.' }
    dotnet "$PSScriptRoot\Preview\Survey.dll"
    if ($LASTEXITCODE) { throw 'Preset validation failed.' }
} else {
    if ($CylinderWorldZip) {
        $CylinderWorldZip=(Resolve-Path -LiteralPath $CylinderWorldZip).Path
        if ((Get-Content $Settings -Raw|ConvertFrom-Json).Mode -ne 'Continental') {
            throw 'Automatic Cylinder World spawn selection requires Continental mode.'
        }
    }
    $preview=Join-Path $PSScriptRoot ('.work\world-'+[guid]::NewGuid().ToString('N'))
    & "$PSScriptRoot\New-Map.ps1" -Game $Game -Settings $Settings -Seed $Seed -OutputDirectory $preview
    $worldFile=Join-Path $preview 'World.json'
}
$world = Get-Content -LiteralPath $worldFile -Raw | ConvertFrom-Json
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
foreach ($key in 'MapSizeX','MapSizeY','MapSizeZ') { $cfg.$key=$world.$key }
foreach ($prop in $world.WorldConfig.PSObject.Properties) {
    $cfg.WorldConfig | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value -Force
}
$cfg.WorldConfig.WorldName='Far Seas'
$cfg.WorldConfig.SaveFileLocation=Join-Path $Destination 'Saves\FarSeas.vcdbs'
foreach ($dir in 'Mods','ModConfig','Saves') { [void][IO.Directory]::CreateDirectory("$Destination\$dir") }
if ($LegacyLayout) {
    Copy-Item -LiteralPath "$PSScriptRoot\Server\Mods\farseas_1.2.0.zip" -Destination "$Destination\Mods"
    Copy-Item -LiteralPath "$PSScriptRoot\Server\ModConfig\farseas.json" -Destination "$Destination\ModConfig"
} else {
    [void][IO.Directory]::CreateDirectory("$Destination\Preview")
    foreach($file in 'Overview.png','Survey.json','World.json'){
        Copy-Item -LiteralPath "$preview\$file" -Destination "$Destination\Preview"
    }
    if(Test-Path -LiteralPath "$preview\Terrain.png"){
        Copy-Item -LiteralPath "$preview\Terrain.png","$preview\Terrain.json" -Destination "$Destination\Preview"
    }
    if(Test-Path -LiteralPath "$preview\Biomes.png"){
        Copy-Item -LiteralPath "$preview\Biomes.png","$preview\Biomes.json" -Destination "$Destination\Preview"
        # Cylinder World uses startingClimate to select the spawn latitude.
        if($CylinderWorldZip){
            $cfg.WorldConfig.WorldConfiguration.startingClimate='temperate'
            $world.WorldConfig.WorldConfiguration.startingClimate='temperate'
            Write-ProfileJson "$Destination\Preview\World.json" $world
        }
    }
    if (Test-Path -LiteralPath "$preview\ModConfig\continental.json") {
        Copy-Item "$preview\Mods\farseas_*.zip" -Destination "$Destination\Mods"
        Copy-Item -LiteralPath "$preview\ModConfig\continental.json" -Destination "$Destination\ModConfig"
        if ($CylinderWorldZip) {
            Copy-Item -LiteralPath $CylinderWorldZip -Destination "$Destination\Mods"
            $side=(Get-Content "$preview\Survey.json" -Raw|ConvertFrom-Json).cylinderSpawn
            Write-ProfileJson "$Destination\ModConfig\cylinderworld.json" @{SpawnHemisphere=$side}
        }
    }
}
Write-ProfileJson $cfgPath $cfg
$launch = '@echo off' + "`r`n" + 'cd /d "' + $Game + '"' + "`r`n" + '"'+ $server + '" --dataPath "%~dp0."' + "`r`n" + 'pause'
[IO.File]::WriteAllText("$Destination\Start server.cmd",$launch,[Text.Encoding]::Default)
"Created $Destination for 127.0.0.1:$Port. Open Start server.cmd to create the world."
