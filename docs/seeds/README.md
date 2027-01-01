# Far Seas · Six consecutive seeds

These maps use **80% grouping** and an **80% ocean target** on a 1,024,000 × 1,024,000 block world. Only the seed changes. Open any map for the full survey.

| 715193 | 715194 | 715195 |
|:---:|:---:|:---:|
| [![Seed 715193](715193.png)](715193.png) | [![Seed 715194](715194.png)](715194.png) | [![Seed 715195](715195.png)](715195.png) |
| 10 continents · 65 islands | 9 continents · 54 islands | 7 continents · 56 islands |
| **715196** | **715197** | **715198** |
| [![Seed 715196](715196.png)](715196.png) | [![Seed 715197](715197.png)](715197.png) | [![Seed 715198](715198.png)](715198.png) |
| 6 continents · 58 islands | 6 continents · 57 islands | 7 continents · 62 islands |

The largest continent holds 19% of the land on seed 715194 and 42.5% on seed 715197. Seed 715198 has the largest square of uninterrupted ocean in this set, about 411,000 blocks per side.

These are ocean-layer previews at 1,024 blocks per sample. The colors show distance from shore. Actual shorelines can change with local terrain, story structures and other mods. Smaller islets appear on the maps but fall below the survey's counting threshold.

## Reproduce a map

Follow the [development setup](../../README.md), then run this from the repository root with your chosen seed. The [gallery settings](settings.json) use lower grouping than the default preset.

~~~powershell
.\New-Map.ps1 -Settings .\docs\seeds\settings.json -Seed 715194
~~~

Use those same two arguments with `.\New-Server.ps1` to create a new world. The numbers above are survey results. Each run searches for landmasses close to the configured targets while favoring large areas of open ocean.
