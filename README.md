# Far Seas

**[Vintage Story Mod DB](https://mods.vintagestory.at/farseas)** · [Stable 1.2.0 kit](https://github.com/Homie-Hills/FarSeas/releases/tag/v1.2.0) · [Six-seed map gallery](docs/seeds/README.md)

## Continental worlds · 1.3.0-dev.1

Far Seas shapes broad ocean basins and continental shelves from the world seed. Vintage Story 1.22.8's standard ocean layer contributes coastal detail. The game still generates terrain, lakes, geology, forests and structures. This mode uses a server-side development build. Use a fresh world and keep the world settings, mod and matching configuration together for the life of the save.

![Continental survey at 80 percent water and 95 percent grouping](docs/procedural.png)

Seed 715193 at 95% grouping and an 80% ocean target. [Compare six seeds at 80% grouping](docs/seeds/README.md) to see how the same settings produce different coastlines.

### Preview or start a world

Use PowerShell 7, .NET 10 with SDK and Vintage Story 1.22.8. Run either command from the repository root to preview the example or prepare a loopback server.

~~~powershell
.\New-Map.ps1 -Seed 715193
.\New-Server.ps1 -Destination '..\Far Seas Continental' -Seed 715193
~~~

Open **Start server.cmd** in the new directory. Its Preview folder contains the map, survey and world settings. Standalone previews go to Preview/Procedural. A null seed rolls a new world each run. To reuse a preview, supply its seed and the same settings with -Seed and -Settings.

### Configure the map

Edit [Server/Procedural.json](Server/Procedural.json) to change the defaults.

- **OceanFraction** targets water coverage. The default 0.80 also sets vanilla Landcover to 20%. The tool sets Landcover scale to 500%.
- **Grouping** ranges from 0 to 1. Higher values give broad continental shelves more influence over small-scale features. The default is 0.95.
- **BasinWidth** targets the side of an uninterrupted ocean square as a fraction of world width. The default is 0.36. The survey counts even small islets as interruptions.
- **ContinentCount**, **IslandCount** and **AverageOceanGap** are preferences. Zero gap allows automatic spacing. Strong grouping tends to connect land into fewer, larger continents. For the example seed, 25 and 60 targets yield seven surveyed continents and 63 islands. Rerunning the search with different settings can select a different geography for the same seed.

The survey combines the continental field with the unblurred vanilla ocean layer on a 1,000 × 1,000 lattice. Each four-connected land area covering at least 0.3% of the map counts as a continent. Areas from 0.005% to below 0.3% count as islands. Smaller islets remain visible. The mean gap averages each counted body's shortest distance to another counted shore. Coast smoothing, spawn, story locations, terrain and mods can affect the final shores. Colors show distance from the coastline.

For a fresh dedicated server, merge the generated World.json into serverconfig.json, preserving the save path and unrelated server settings. Install the matching Mods and ModConfig contents. Never load two versions of Far Seas together.

### Cylinder World

To include Cylinder World, pass -CylinderWorldZip with the path to its 1.1.2 zip when creating a new server. The script selects the hemisphere with surveyed land near the expected temperate spawn. This estimate assumes the default climate settings. The preview omits the wrap seam, poles and moved spawn. On seed 715193 with the default Continental settings, a fresh test verified dry ground at northern spawn X 512000, Z 263425 at Y 150 with sea level 110. Check other seeds separately.

### Vanilla mode

Set Mode to Vanilla to tune only the two vanilla ocean settings. This mode uses no Far Seas server mod and ignores OceanFraction, BasinWidth and Grouping. Use a separate output directory for previews of different modes.

### Legacy worlds and tests

For existing 1.2.0 worlds, keep the [original kit](https://github.com/Homie-Hills/FarSeas/releases/download/v1.2.0/FarSeas-1.2.0.zip) and [versioned instructions](https://github.com/Homie-Hills/FarSeas/blob/v1.2.0/README.md). From this checkout, run `.\Source\Build.ps1` to build the legacy version and use `.\New-Server.ps1 -LegacyLayout` to create a fresh legacy profile.

With the game and build tools installed, run `python tests/procedural.py` to check the procedural modes. Run `python tests/layouts.py` after building the legacy kit to check the original layouts.
