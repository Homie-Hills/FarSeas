# Far Seas · Six consecutive seeds

Far Seas 1.3.0 generates these 2,457,600 × 2,457,600 block worlds with [regional terrain](../../README.md#regional-terrain). The survey requires **6–10 continents** and **at least 192,000 blocks between mainland shores**. These 39 continents average 609,737 blocks wide, and 27 span at least 500,000 blocks. Open a map to see it at full resolution.

| 715193 | 715194 | 715195 |
|:---:|:---:|:---:|
| [![Seed 715193](715193.png)](715193.png) | [![Seed 715194](715194.png)](715194.png) | [![Seed 715195](715195.png)](715195.png) |
| 8 continents · 41 islands | 6 continents · 58 islands | 6 continents · 64 islands |
| 194,647 blocks · 79.6% water | 203,150 blocks · 81.2% water | 205,881 blocks · 79.8% water |
| [![Biomes 715193](715193-biomes.png)](715193-biomes.png) | [![Biomes 715194](715194-biomes.png)](715194-biomes.png) | [![Biomes 715195](715195-biomes.png)](715195-biomes.png) |
| Mean width 543,744 | Mean width 726,630 | Mean width 589,824 |
| **715196** | **715197** | **715198** |
| [![Seed 715196](715196.png)](715196.png) | [![Seed 715197](715197.png)](715197.png) | [![Seed 715198](715198.png)](715198.png) |
| 6 continents · 39 islands | 6 continents · 66 islands | 7 continents · 63 islands |
| 197,848 blocks · 80.1% water | 214,952 blocks · 80.1% water | 213,075 blocks · 80.0% water |
| [![Biomes 715196](715196-biomes.png)](715196-biomes.png) | [![Biomes 715197](715197-biomes.png)](715197-biomes.png) | [![Biomes 715198](715198-biomes.png)](715198-biomes.png) |
| Mean width 668,877 | Mean width 593,510 | Mean width 565,248 |

Distances beside the water percentages are the shortest surveyed mainland gaps, including the route across Cylinder World's default east–west seam. Islands may lie along the way. Seed 715197 has the widest minimum gap. Seed 715194 has the largest uninterrupted square of ocean, about 605,000 blocks across.

Each survey sample spans 2,457.6 blocks. The upper maps show distance from shore and the lower ones show the [biome profiles](../../README.md#continental-biomes). Actual shores can change with local terrain, story structures and other mods. Smaller islets appear on the maps but fall below the survey's counting threshold.

## Reproduce a map

Follow the [setup instructions](../../README.md), then run this from the repository root with your chosen seed. The [gallery settings](settings.json) use 80% grouping and an 80% ocean target.

~~~powershell
.\New-Map.ps1 -Settings .\docs\seeds\settings.json -Seed 715194
~~~

Use those same two arguments with `.\New-Server.ps1` to create a new world. The numbers above are survey results. Each run searches for landmasses close to the configured targets while favoring large areas of open ocean.
