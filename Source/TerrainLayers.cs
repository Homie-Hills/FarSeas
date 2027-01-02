using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using static System.Math;

namespace FarSeas;

internal static class TerrainLayers
{
    // Extra resolution in the lowlands keeps valley floors and plains smooth.
    static readonly int[] Levels={-5,0,4,8,12,17,23,30,39,50,63,78,95,114,135,158,183,208,233,258};

    public static void Install(ICoreServerAPI api,GenMaps maps,Continental p)
    {
        p.Terrain.Validate();
        var wm=api.WorldManager;
        if(wm.MapSizeY!=TerrainSettings.WorldHeight)
            throw new InvalidOperationException("[Far Seas] Regional terrain requires a fresh 512-high world.");
        if(maps.landformsGen is RegionalLayer)return;
        var landscape=new Landscape(p);
        int first=InstallProfiles(wm);
        int Step(int span)=>wm.RegionSize/span;
        maps.landformsGen=new RegionalLayer(p.Seed,Step(maps.noiseSizeLandform),
            (x,z,_)=>first+Profile(landscape.Elevation(x,z),x,z,p.Seed));
        // The range field already supplies uplift. Avoid unrelated spikes
        // from vanilla upheaval inside fields and valley floors.
        maps.upheavelGen=new RegionalLayer(p.Seed,Step(maps.noiseSizeUpheavel),(x,z,_)=>0);
        maps.climateGen=new RegionalLayer(p.Seed,Step(maps.noiseSizeClimate),(x,z,climate)=>{
            int rain=(int)Round(.9*landscape.Rain(x,z)+.1*((climate>>8)&255));
            return (climate & ~0xff00) | (rain<<8);
        },maps.climateGen);
        maps.forestGen=new RegionalLayer(p.Seed,Step(maps.noiseSizeForest),
            (x,z,_)=>(int)Round(landscape.Forest(x,z)));
        maps.bushGen=new RegionalLayer(p.Seed,Step(maps.noiseSizeShrubs),
            (x,z,_)=>(int)Round(landscape.Shrubs(x,z)));
        api.Logger.Notification("[Far Seas] Regional terrain active. Biome scale {0}, range scale {1}, relief {2}.",
            p.Terrain.BiomeScale,p.Terrain.RangeScale,p.Terrain.Relief);
    }

    // Append profiles without renumbering the vanilla landforms referenced by
    // story locations. GenTerra blends their weights and adds local detail.
    static int InstallProfiles(IWorldManagerAPI wm)
    {
        var forms=NoiseLandforms.landforms;
        var original=forms.LandFormsByIndex;
        int first=original.Length;
        var all=new LandformVariant[first+Levels.Length];
        original.CopyTo(all,0);
        for(int i=0;i<Levels.Length;i++){
            int lift=Levels[i];
            float center=TerraGenConfig.seaLevel+lift;
            float spread=Min(33,8+Max(0,lift)*.15f);
            var form=new LandformVariant{
                Code=new AssetLocation("farseas","relief-"+i),
                Weight=0,
                TerrainOctaves=new double[]{.42,.57,.8,1,.82,.57,.33,.18,.09,.045},
                TerrainOctaveThresholds=new double[10],
                TerrainYKeyPositions=new[]{(center-spread)/wm.MapSizeY,(center+spread)/wm.MapSizeY},
                TerrainYKeyThresholds=new[]{1f,0f}
            };
            form.Init(wm,first+i);
            all[first+i]=form;
        }
        forms.LandFormsByIndex=all;
        return first;
    }

    // Interleave adjacent profiles at fractional heights. Native smoothing
    // averages the cells, avoiding staircase contours at profile boundaries.
    static int Profile(double height,int x,int z,int seed)
    {
        int hi=1;
        while(hi<Levels.Length-1 && Levels[hi]<height)hi++;
        double t=(height-Levels[hi-1])/(Levels[hi]-Levels[hi-1]);
        uint hash=unchecked((uint)x*0x9e3779b9u ^ (uint)z*0x85ebca6bu ^ (uint)seed);
        hash^=hash>>16; hash=unchecked(hash*0x7feb352du); hash^=hash>>15;
        return hash/4294967296.0<t?hi:hi-1;
    }

    sealed class RegionalLayer(int seed,int step,System.Func<int,int,int,int> sample,MapLayerBase source=null)
        : MapLayerBase(seed)
    {
        public override int[] GenLayer(int x,int z,int width,int height)
        {
            var result=source?.GenLayer(x,z,width,height)??new int[width*height];
            for(int j=0;j<height;j++)
            for(int i=0;i<width;i++){
                int k=j*width+i;
                result[k]=sample((x+i)*step,(z+j)*step,result[k]);
            }
            return result;
        }
    }
}
