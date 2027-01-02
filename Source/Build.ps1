param([string]$Game="$env:APPDATA\Vintagestory", [switch]$ProceduralOnly, [string]$ContinentalOutput)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$version=(Get-Content -LiteralPath "$PSScriptRoot\modinfo.json" -Raw | ConvertFrom-Json).version
[void][IO.Directory]::CreateDirectory("$root\Server\Mods")
if((Get-Item "$Game\Vintagestory.dll").VersionInfo.ProductVersion -ne '1.22.8'){throw 'Requires Vintage Story 1.22.8'}
$csc=dotnet --list-sdks | ForEach-Object {
    if ($_ -match '^([0-9.]+) \[(.*)\]$') { Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll" }
} | Select-Object -Last 1
$rt=dotnet --list-runtimes | ForEach-Object {
    if ($_ -match '^Microsoft.NETCore.App (10\.[0-9.]+) \[(.*)\]$') { Join-Path $Matches[2] $Matches[1] }
} | Select-Object -Last 1
if(!$rt -or !$csc){throw 'Install .NET 10 runtime and SDK 8 or later'}
$refs=@(Get-ChildItem $rt -Filter 'System*.dll' | Where-Object Name -NotMatch '\.Native' | ForEach-Object { "/r:$($_.FullName)" })
$modrefs='VintagestoryAPI.dll','Mods\VSEssentials.dll','Lib\Newtonsoft.Json.dll','Lib\protobuf-net.dll' | ForEach-Object { "/r:$Game\$_" }
$tmp=Join-Path $root (".work\build-"+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($tmp)
if ($ContinentalOutput) {
    dotnet $csc /nologo /nostdlib /nowarn:1701 /target:library /optimize+ /deterministic "/out:$tmp\FarSeas.dll" $refs $modrefs "$PSScriptRoot\Continental.cs" "$PSScriptRoot\ContinentalMod.cs" "$PSScriptRoot\Terrain.cs" "$PSScriptRoot\Biomes.cs" "$PSScriptRoot\TerrainLayers.cs"
    if($LASTEXITCODE){throw 'Continental mod build failed'}
    Copy-Item "$PSScriptRoot\continental-modinfo.json" "$tmp\modinfo.json"
    $version=(Get-Content "$tmp\modinfo.json" -Raw | ConvertFrom-Json).version
    [void][IO.Directory]::CreateDirectory($ContinentalOutput)
    Compress-Archive -Path "$tmp\*" -DestinationPath "$ContinentalOutput\farseas_$version.zip" -Force
    return
}
if ($ProceduralOnly) {
    dotnet $csc /nologo /nostdlib /nowarn:1701 /target:exe /main:FarSeas.Vanilla /optimize+ /deterministic "/out:$tmp\Vanilla.dll" $refs $modrefs "$PSScriptRoot\Vanilla.cs" "$PSScriptRoot\Survey.cs" "$PSScriptRoot\Geography.cs" "$PSScriptRoot\Continental.cs" "$PSScriptRoot\Basins.cs" "$PSScriptRoot\Terrain.cs" "$PSScriptRoot\Biomes.cs" "$PSScriptRoot\TerrainPreview.cs" "$PSScriptRoot\BiomeSurvey.cs" "$PSScriptRoot\Drainage.cs"
    if ($LASTEXITCODE) { throw 'Vanilla survey build failed' }
    Copy-Item "$root\Preview\Survey.runtimeconfig.json" "$tmp\Vanilla.runtimeconfig.json"
    return "$tmp\Vanilla.dll"
}
dotnet $csc /nologo /nostdlib /nowarn:1701 /target:library /optimize+ /deterministic "/out:$tmp\FarSeas.dll" $refs $modrefs "$PSScriptRoot\Geography.cs" "$PSScriptRoot\WorldGen.cs"
if($LASTEXITCODE){ throw 'Server mod build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\modinfo.json" -Destination $tmp
Compress-Archive -Path "$tmp\*" -DestinationPath "$root\Server\Mods\farseas_$version.zip" -Force
if(Test-Path "$PSScriptRoot\Survey.cs"){
    dotnet $csc /nologo /nostdlib /target:exe /optimize+ /deterministic "/out:$root\Preview\Survey.dll" $refs "$PSScriptRoot\Geography.cs" "$PSScriptRoot\Survey.cs"
    if($LASTEXITCODE){throw 'Survey build failed'}
}
dotnet "$root\Preview\Survey.dll"
if($LASTEXITCODE){throw 'Survey failed'}
