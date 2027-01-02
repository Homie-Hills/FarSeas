# Far Seas

**[Vintage Story Mod DB](https://mods.vintagestory.at/farseas)** · [Download the 1.3.0 kit](https://github.com/Homie-Hills/FarSeas/releases/download/v1.3.0/FarSeas-1.3.0.zip) · [Six-seed map gallery](docs/seeds/README.md)

## Install Far Seas 1.3.0

**Fresh world required · Vintage Story 1.22.8 · Server only.** Keep existing saves on the exact mod and configuration that created them. Disable Earth and other ocean generators. Cylinder World 1.1.2 is optional.

The [complete kit](https://github.com/Homie-Hills/FarSeas/releases/download/v1.3.0/FarSeas-1.3.0.zip) includes a ready-made **Continental-715193** folder. You can install this example without compiling anything. If you downloaded the mod from Mod DB, you still need the two matching JSON files.

1. Stop the server and use a new server profile with a new save path. Put the intact [farseas_1.3.0.zip](https://github.com/Homie-Hills/FarSeas/releases/download/v1.3.0/farseas_1.3.0.zip) in Mods.
2. Put [continental.json](https://github.com/Homie-Hills/FarSeas/releases/download/v1.3.0/continental.json) in ModConfig. Merge [World.json](https://github.com/Homie-Hills/FarSeas/releases/download/v1.3.0/World.json) into serverconfig.json, preserving unrelated settings and the new save path. Use the files from Continental-715193 together. The source tree's Server/World.json and farseas.json belong to the legacy 1.2.0 generator.
3. For Cylinder World, follow [the additional setup](#cylinder-world) before starting. Start the server and check Logs/server-main.log for “Registered 24 terrestrial biomes” and “Continental shelves active”. Use /fsbiome while playing.

For another seed, [generate a complete matching set](#preview-or-start-a-world). Changing only the seed in the server configuration will fail validation.

## Continental worlds · 1.3.0

Far Seas shapes ocean basins, continental shelves, mountain ranges and broad vegetation regions from the world seed. Vintage Story 1.22.8 generates the local terrain, geology, plants, structures and coastal detail. Far Seas runs on the server. Joining players need no Far Seas installation. Use a fresh world and keep the world settings, mod and matching configuration together for the life of the save.

![Seed 715193 with eight continents and 41 islands](docs/procedural.png)

Seed 715193 has eight continents, 41 islands and 79.6% water. Its continents average 543,744 blocks wide and the nearest two shores are about 195,000 blocks apart. [Compare six seeds](docs/seeds/README.md) generated with the same settings.

The default world is 2,457,600 blocks on each side. The generator places separate shelves, bends their coastlines and checks the resulting shores. It requires six to ten surveyed continents with at least 192,000 blocks between mainlands. Both the average mainland width and a majority of individual widths must reach 500,000 blocks. Small islands can break up a voyage. If no candidate passes, the preview stops with an error.

### Continental biomes

![Seed 715193 shown by biome](docs/seeds/715193-biomes.png)

Each mainland gets three broad regions. The generator estimates moisture from prevailing winds, upwind seas and intervening ridges. It finds wet and dry centers and a third area away from them. Regions spread over connected land, following valleys more easily than crossing ridges or sharp moisture changes. Latitude influences the local climate and the available profiles. The generator adjusts the cost of reaching each center when a region would be too small. Highlands, ice, coastal wetlands, salt pans and smaller rain shadows can interrupt them. Across the six example worlds, 113 of 117 primary regions cover 25–50% of their mainland after these changes. Area includes disconnected patches of the same biome.

Use `/fsbiome` in game to identify the Far Seas profile. Server mods can call `ContinentalMod.BiomeAt(x,z)` with absolute block coordinates. The [24 profiles](Source/Biomes.cs) control rainfall, tree and shrub density, with regional hill height and dune relief. The game selects local plants and blocks according to its own rules. The profiles do not add custom species, guarantee particular surface materials or simulate flooding. The lookup approximates the shoreline and returns null over open water.

Biomes.png uses the [Earth reference palette](tools/biomes/README.md) with brighter midtones. Biomes.json lists the color key, sample counts, per-continent land shares and a comparison between sheltered and other lowlands. Three real landscapes inform each profile. No online service is needed to generate or play a world.

### Regional terrain

![Regional relief and vegetation around the northern starting area on seed 715193](docs/terrain.png)

This 128,000-block-wide view centers on the expected Cylinder World spawn on seed 715193. Dark greens indicate greater potential tree cover. Light green and gold indicate open or drier lowlands. Brown and white indicate increasing elevation. Water shading follows distance to shore. The map predicts regional patterns before the game adds individual trees, snow, caves, small lakes and local terrain. The drainage model shapes valleys without placing water blocks or simulating flowing rivers.

New Continental worlds use a height of 512 blocks with sea level at 220. The terrain model follows winding belts of uplift, cuts valleys through them and blends 20 elevation profiles using the game's terrain generator. Tropical winds carry moisture west and temperate winds carry it east. The survey tracks the shelter from upwind mountains along each path. The rain deficit decays inland and resets over water. Standalone generation uses a hot central start and sets the pole-to-equator distance to half the map size. Cylinder World supplies its own latitude and temperature.

Before placing local relief, the survey routes drainage on a 2,000 × 2,000 grid. It finds spill paths from enclosed basins and counts upstream cells. Tributaries join wider valleys, with variation from V-shaped cuts to broad floors. The survey stores channel direction, relative catchment size and rain shadows with the regional biome map. Use a fresh world for 1.3.0. Older saves need their original mod and configuration.

Across seeds 715193–715198, the mean sampled mountain-belt crossing grew from about 12,200 to 21,900 blocks. The survey counts continuous horizontal and vertical runs of land where the uplift field reaches 0.5 or higher, on the same 1,000 × 1,000 grid. That measure includes valleys inside a range. It does not measure the width of a single peak.

In [Procedural.json](Server/Procedural.json), edit the `Terrain` object to change these defaults before generating a new world.

| Setting | Default | Effect |
| --- | ---: | --- |
| RegionalBiomes | true | Fit regional boundaries to mainland area. False selects the earlier noise-based vegetation model. |
| BiomeScale | 140,000 | Scale of moisture variations inside regions, in blocks. |
| RangeScale | 232,000 | Scale in blocks of mountain belts. Local valleys and ridges retain finer detail. |
| Relief | 1.0 | Multiplier for hills and mountains, from 0.25 to 1.25. High peaks taper near the world ceiling. |

Terrain.png shows the starting region. Terrain.json gives its bounds, sampling interval and predictions. Open lowlands have less than 28 blocks of relief above sea level and a forest value below 35. Wooded samples are below 120 blocks above sea level with a forest value above 180. High relief starts 140 blocks above sea level.

Omit `Terrain` or set it to null for a new 256-high world with the previous local terrain generator. Use a separate preview directory for each configuration. Keep existing saves on their original build and settings.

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
- **Grouping** ranges from 0 to 1. Higher values give broad continental shelves more influence over small-scale features. The default is 0.8.
- **BasinWidth** targets the side of an uninterrupted ocean square as a fraction of world width. The default is 0.36. The survey counts even small islets as interruptions.
- **MinimumMeanContinentWidth** sets the threshold for the average and a strict majority of surveyed mainland widths. Width spans the west and east edges of sampled land, including bays. Islands are excluded. Set zero to disable the checks.
- **MinimumContinentGap** sets the minimum mainland separation in blocks. The survey checks every pair including the route across the east–west seam, assuming the default 512-block inset on each side. The measured minimum appears as `minimumContinentGap` in Survey.json. For smaller worlds, scale the gap down with the world width.
- **ContinentCount** and **ContinentCountTolerance** set the accepted range when the minimum gap is positive. The default is 8 ± 2. Set the tolerance to zero to require an exact surveyed count. A zero or omitted minimum gap selects the dev.2 generator, where the count is a preference and the tolerance is ignored.
- **IslandCount** and **AverageOceanGap** are preferences. The average includes islands. Zero disables the average target.

The survey combines the continental field with the unblurred vanilla ocean layer on a 1,000 × 1,000 lattice. Each four-connected land area covering at least 0.3% of the map counts as a continent. Areas from 0.005% to below 0.3% count as islands. Smaller islets remain visible. The mean gap averages each counted body's shortest distance to another counted shore. Coast smoothing, spawn, story locations, terrain and mods can affect the final shores. Colors show distance from the coastline.

For a fresh dedicated server, merge the generated World.json into serverconfig.json, preserving the save path and unrelated server settings. Install the matching Mods and ModConfig contents. Never load two versions of Far Seas together.

### Cylinder World

To include Cylinder World, pass -CylinderWorldZip with the path to its 1.1.2 zip when creating a new server. The script selects a temperate start and the hemisphere with surveyed land near the expected spawn. This estimate assumes default Cylinder World settings. When installing manually, set startingClimate to temperate in WorldConfig.WorldConfiguration and SpawnHemisphere in ModConfig/cylinderworld.json to the cylinderSpawn value in Survey.json (north for 715193). The preview omits the wrap seam and polar walls. Check other seeds separately.

A dedicated server running the default settings and Cylinder World 1.1.2 on seed 715193 selected absolute X 1,228,800 and Z 632,189. The spawn column had dry forest floor at Y 240 in the temperate conifer profile. The server loaded the save again and stopped cleanly.

### Vanilla mode

Set Mode to Vanilla to tune only the two vanilla ocean settings. This mode uses no Far Seas server mod and ignores Terrain, OceanFraction, BasinWidth, Grouping, MinimumMeanContinentWidth, MinimumContinentGap and ContinentCountTolerance. Use a separate output directory for previews of different modes.

### Legacy worlds and tests

For existing 1.2.0 worlds, keep the [original kit](https://github.com/Homie-Hills/FarSeas/releases/download/v1.2.0/FarSeas-1.2.0.zip) and [versioned instructions](https://github.com/Homie-Hills/FarSeas/blob/v1.2.0/README.md). From this checkout, run `.\Source\Build.ps1` to build the legacy version and use `.\New-Server.ps1 -LegacyLayout` to create a fresh legacy profile.

With the game and build tools installed, run `python tests/procedural.py` to check the procedural modes. Run `python tests/layouts.py` after building the legacy kit to check the original layouts.
