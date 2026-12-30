# Far Seas

Far Seas is a server-side world generation mod for **Vintage Story 1.22.8**. Choose how many continents and islands to generate and how much ocean to cross between them. The default map has seven continents and nine named islands. Far Seas shapes the coastline and adds freshwater basins with winding channels. The game generates local terrain, rocks, forests and natural ponds.

**[Download the complete 1.2.0 kit](https://github.com/Homie-Hills/FarSeas/releases/download/v1.2.0/FarSeas-1.2.0.zip)** · [Vintage Story Mod DB](https://mods.vintagestory.at/farseas) · [Release notes](https://github.com/Homie-Hills/FarSeas/releases/tag/v1.2.0) · [World settings](Server/World.json) · [Geography](Server/ModConfig/farseas.json)

![Far Seas coastline preview with seven continents and nine named islands](docs/world.png)

The preview samples the ocean layer every 1,024 blocks. The colors show distance from shore. Local elevation and inland water appear when the game generates terrain.

| Default preset | Survey result |
| --- | ---: |
| Seed | 715191 |
| World width and length | 6,144,000 blocks each |
| Ocean coverage | 93.2% |
| Mean nearest ocean crossing, including islands | 539,071 blocks |
| Share of land on the seven continents | 98.8% |
| Mean east–west extent of a continent | 940,032 blocks |
| Mean widest uninterrupted east–west span | 746,057 blocks |

## Start a world

**Use a fresh save.** Keep the same mod version, configuration and world settings throughout the life of that save. Changing the generator can leave seams in new chunks. Far Seas requires no installation on joining clients.

### Windows local server

1. Extract the complete release kit. Open **Chart.html** in a browser to explore the preset offline.
2. With PowerShell 7, .NET 10 and Vintage Story 1.22.8 installed, run the command below from the extracted kit folder. Supply an unused directory. The script uses the default Windows game path unless you pass `-Game`.
3. Open **Start server.cmd** in the new directory. Check `Logs/server-main.log` for `[Far Seas] Ocean layer active` followed by the counts and measured gap. The default world has size 6144000, seed 715191 and 16 bodies. Connect to `127.0.0.1:42424`. Use `/stop` in the server console for a clean shutdown.

```powershell
.\New-Server.ps1 -Destination '..\Far Seas Server'
```

The script creates a loopback-only server. For a multiplayer host, follow the manual installation steps.

### Dedicated server

1. Generate a default server configuration in a fresh data directory and leave the server stopped.
2. Copy the **contents** of the kit's `Server/Mods` and `Server/ModConfig` folders to the same folders in the server data directory. Leave `farseas_1.2.0.zip` intact. The mod requires `ModConfig/farseas.json`.
3. Merge [Server/World.json](Server/World.json) into `serverconfig.json`. It contains only the world settings. Preserve the host's other settings and point `WorldConfig.SaveFileLocation` to a new save. Include the top-level map dimensions and the nested `worldWidth` and `worldLength` strings.
4. Start the server and check for the ocean activation message before exploring. If Far Seas reports that it is inactive, stop and check the world size, seed and installed mods. Avoid combining it with Earth, Cylinder World or another ocean generator.

## Change the geography

Edit [farseas.json](Server/ModConfig/farseas.json) in the kit, then run `dotnet Preview/Survey.dll` or double-click **Refresh preview.cmd** on Windows. Reopen **Chart.html** after a successful survey. Create a fresh server profile to use the changes.

| Setting | Default | What it controls |
| --- | ---: | --- |
| `ContinentCount` | 7 | Number of mainland bodies, at least one. The first contains spawn. |
| `IslandCount` | 9 | Number of named islands, including zero. The combined limit is 100 landmasses. Small coastal islets may also form. |
| `AverageOceanGap` | 0 | Set a positive target in blocks for the mean nearest crossing. Zero keeps automatic spacing. A single landmass requires zero. |

For example, change these three fields in the existing file to make a world with shorter crossings. Keep the other fields, including `Bodies`.

```json
{
  "ContinentCount": 9,
  "IslandCount": 12,
  "AverageOceanGap": 300000
}
```

At zero gap the generator keeps the authored positions and takes the first requested entries of each type. Omitting a count uses all templates of that type. A positive target or a count beyond the available templates activates seeded placement. It centers the first continent at spawn, adds any extra bodies, and scales down shapes when needed to keep their coasts apart. A shorter target can leave more open water around the edges. Custom layouts need matching spawn coordinates. Use the absolute coordinates in the chart.

For each landmass, the survey estimates the shortest shore-to-shore crossing along straight lines between centers. The mean gives each continent and island equal weight. Individual trips vary. The chart reports both the target and the measured result. If the layout cannot fit, the survey reports the problem before the server starts. Reduce the target or enlarge the world if it exceeds the layout maximum.

### Other settings

- `ContinentScale` and `IslandScale` resize their respective landmasses. `Ruggedness` controls coastal detail from 0 to 1.3.
- Each body has a center relative to the world midpoint. Each `Parts` row holds the X and Z offsets, width, length, tilt in degrees and shape number. A positive width adds land. A negative width cuts a bay. The generator applies the rows in order.
- `BasinChance` sets the probability of an extra basin in an eligible 8,192-block cell. The default is 0.42. `StarterBasin` adds a separate basin near the world center. Channels use still freshwater blocks.
- If you change the seed or size, match both configuration files. Check that the origin remains inland and every continent fits inside the map.

## Inland terrain

![Seven local maps rendered from surface blocks in a dedicated-server test](docs/inland.png)

These 512 × 512 samples came from a modded dedicated-server test near the seven mainland centers. Exposed freshwater covered 2.6% to 13.2% of the sampled areas. Snow, ice, foliage and other mods can change what is visible. The gold dots mark the sampling locations used with the optional Spawn Choice mod.

## Build from source

The GitHub source archive contains the code and preset. For ready-to-run files, use the [release kit](https://github.com/Homie-Hills/FarSeas/releases/latest). To build on Windows, install PowerShell 7, .NET SDK 8 or later, the .NET 10 runtime and Vintage Story 1.22.8. Run the following command from the repository root.

```powershell
.\Source\Build.ps1
```

The build uses the local game assemblies, writes the server mod to `Server/Mods`, compiles the survey utility and regenerates the preview. Use `-Game` to select a different installation directory. The game assemblies stay on your machine.
