using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using static System.Math;

namespace FarSeas;

public sealed class Coasts : ModSystem
{
    public override bool ShouldLoad(EnumAppSide side) => side==EnumAppSide.Server;
    public override double ExecuteOrder() => .16; // after GenMaps
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.InitWorldGenerator(() => {
            var p=api.ModLoader.GetModSystem<Freshwater>().Settings;
            if (p==null) return;
            var maps=api.ModLoader.GetModSystem<GenMaps>();
            maps.oceanGen=new Ocean(p,api.WorldManager.RegionSize/maps.noiseSizeOcean);
            api.Logger.Notification("[Far Seas] Ocean layer active. Size {0}, seed {1}, {2} bodies, basin chance {3}",
                p.Size,p.Seed,p.Active.Length,p.BasinChance);
            api.Logger.Notification("[Far Seas] Continents {0}, islands {1}, mean nearest ocean gap {2:0} blocks",
                Array.FindAll(p.Active,b=>!b.Island).Length,Array.FindAll(p.Active,b=>b.Island).Length,p.MeanGap);
        },"standard");
    }

    sealed class Ocean : MapLayerBase
    {
        readonly Preset p;
        readonly int step;
        public Ocean(Preset p,int step) : base(p.Seed) { this.p=p; this.step=step; }
        public override int[] GenLayer(int x,int z,int width,int height)
        {
            var data=new int[width*height];
            for(int j=0;j<height;j++)
            for(int i=0;i<width;i++) {
                double d=p.Coast((x+i)*step-p.Size/2,(z+j)*step-p.Size/2);
                // Grade from shore to deep ocean in a few hundred blocks.
                double t=Clamp((120-d)/480,0,1);
                data[j*width+i]=(int)Round(255*t*t*(3-2*t));
            }
            return data;
        }
    }
}

public sealed class Freshwater : ModSystem
{
    internal Preset Settings;
    GlobalConfig blocks;
    int sea;
    public override bool ShouldLoad(EnumAppSide side) => side==EnumAppSide.Server;
    public override double ExecuteOrder() => .05; // after terrain, before rock strata
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.InitWorldGenerator(() => {
            Settings=null;
            var p=api.LoadModConfig<Preset>("farseas.json");
            var wm=api.WorldManager;
            if (p==null || p.Size!=wm.MapSizeX || p.Size!=wm.MapSizeZ || p.Seed!=wm.Seed ||
                wm.ChunkSize!=32 || api.ModLoader.IsModEnabled("earth") || api.ModLoader.IsModEnabled("cylinderworld"))
            {
                api.Logger.Error("[Far Seas] Inactive. Check farseas.json, Earth/Cylinder World and actual seed {0}, size {1} x {2}.",wm.Seed,wm.MapSizeX,wm.MapSizeZ);
                return;
            }
            p.Prepare();
            blocks=GlobalConfig.GetInstance(api);
            sea=TerraGenConfig.seaLevel;
            Settings=p;
        },"standard");
        api.Event.ChunkColumnGeneration(Carve,EnumWorldGenPass.Terrain,"standard");
    }

    void Carve(IChunkColumnGenerateRequest req)
    {
        var p=Settings;
        if (p==null) return;
        int x=req.ChunkX*32-p.Size/2, z=req.ChunkZ*32-p.Size/2;
        var basin=p.BasinAt(x,z);
        if (!basin.Near(x+16,z+16) || p.Coast(x+16,z+16)<480) return;
        var chunks=req.Chunks;
        var map=chunks[0].MapChunk;
        var terrain=map.WorldGenTerrainHeightMap;
        var rain=map.RainHeightMap;
        int high=0;
        for(int i=0;i<1024;i++) {
            double d=basin.Depth(x+i%32,z+i/32);
            int top=terrain[i];
            // Taper the cut into existing slopes. Never raise submerged terrain.
            int bed=d>0 ? sea-1-(int)Ceiling(d) :
                sea-1+(int)(-d*.27+d*d*.008);
            if (top>bed) {
                for(int y=top;y>bed;y--) {
                    var data=chunks[y/32].Data;
                    int index=(y%32)*1024+i;
                    data.SetBlockUnsafe(index,0);
                    data.SetFluid(index,y<sea ? blocks.waterBlockId : 0);
                }
                // Seal the floor where the original terrain overhung a hollow.
                for(int y=bed; y>=bed-3; y--) {
                    var data=chunks[y/32].Data;
                    int index=(y%32)*1024+i;
                    data.SetFluid(index,0);
                    data.SetBlockUnsafe(index,blocks.defaultRockId);
                }
                terrain[i]=(ushort)bed;
                rain[i]=(ushort)Max(sea-1,bed);
            }
            high=Max(high,rain[i]);
        }
        map.YMax=(ushort)high;
    }
}
