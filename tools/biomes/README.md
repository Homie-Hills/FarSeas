# Far Seas geography references

[sites.txt](sites.txt) groups 72 real landscapes into 24 Far Seas profiles, three landscapes per profile. The scope covers the 14 terrestrial groups described in the [RESOLVE ecoregions catalog](https://developers.google.com/earth-engine/datasets/catalog/RESOLVE_ECOREGIONS_2017) with additional distinctions for climate, relief and surface features. These game profiles are a design selection. Many sites include a mix of habitats.

## Rebuild the reference atlas

Run these from the repository root in Python with requests, Pillow and NumPy installed. The first script needs internet access on a cold cache.

~~~powershell
python tools/biomes/collect.py
python tools/biomes/atlas.py
~~~

The cache under `.work/atlas` contains 144 original 640 × 640 JPEG map exports, a center terrain tile per site and sites.csv and sites.json with coordinates, measurements and source URLs. The self-contained `.work/Biome-atlas.html` switches between the two views. Map views come from [NASA GIBS](https://nasa-gibs.github.io/gibs-api-docs/access-basics/) using [Blue Marble](https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation/base-topography-bathymetry/) natural color and shaded relief with bathymetry. Numeric elevations use [Mapzen Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) in Terrarium format.

Each site gets its central color after a simple blue-water filter. Elevation relief is the 95th minus 5th percentile in a central sample clipped to the tile. The collector reports median RGB and median relief across each trio. [BiomeCatalog](../../Source/Biomes.cs) stores those estimates. Relief adjusts regional hill amplitude on a compressed scale. The map brightens the measured midtones. Rainfall and vegetation weights are hand tuned. Imagery is a reference, and local block colors and tree species remain game dependent.

The wind model takes inspiration from the [Oregon rain shadow](https://science.nasa.gov/earth/earth-observatory/oregon-rain-shadow-79247/) and the [Bolivian Andes](https://science.nasa.gov/earth/earth-observatory/bolivian-andes-8830/). The survey compares the share of hot desert, cold desert, dunes and salt pans on low ground below 65 blocks above sea level, within 73% of the equator-to-pole distance. Strong lee samples have a modeled shadow value above 0.70. The reported comparison measures the generator's behavior. It has no independent meteorological calibration.

## Browse procedural surveys

Pass one or more preview folders from New-Map.ps1 with regional biomes enabled to generate `.work/Far-Seas.html`. This step only needs Python's standard library.

~~~powershell
python tools/biomes/gallery.py Preview/Procedural
~~~
