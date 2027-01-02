using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;

namespace FarSeas;

public sealed class ContinentalMod : ModSystem
{
    Landscape regions;
    public Biome BiomeAt(int x,int z)=>regions?.Habitat(x,z).Type;
    public override bool ShouldLoad(EnumAppSide side)=>side==EnumAppSide.Server;
    public override double ExecuteOrder()=>.16;
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.ChatCommands.Create("fsbiome").WithDescription("Show the Far Seas terrestrial biome at your position.")
            .RequiresPrivilege(Privilege.chat).RequiresPlayer().HandleWith(args=>{
                var pos=args.Caller.Player.Entity.Pos;
                var biome=BiomeAt((int)pos.X,(int)pos.Z);
                return TextCommandResult.Success(biome==null?"No terrestrial biome here.":$"{biome.Name} (farseas:{biome.Code})");
            });
        api.Event.InitWorldGenerator(()=>{
            var p=api.LoadModConfig<Continental>("continental.json");
            var wm=api.WorldManager;
            if(p==null || wm.Seed!=p.Seed || wm.MapSizeX!=p.Size || wm.MapSizeZ!=p.Size ||
                p.Size<=0 || !(p.Frequency>0 && p.Detail>0 && p.Grouping>=0 && p.Grouping<=1)
                || api.ModLoader.IsModEnabled("earth"))
                throw new InvalidOperationException("[Far Seas] Supply the matching continental.json and world settings for this fresh world. Disable Earth.");
            var maps=api.ModLoader.GetModSystem<GenMaps>();
            if(maps.oceanGen==null || maps.noiseSizeOcean<=0)
                throw new InvalidOperationException("[Far Seas] The standard ocean generator is missing.");
            if(maps.oceanGen is not Shelves)
                maps.oceanGen=new Shelves(p,maps.oceanGen,maps.requireLandAt,wm.RegionSize/maps.noiseSizeOcean);
            if(p.Terrain?.RegionalBiomes==true){
                if(p.Biomes==null)throw new InvalidOperationException("[Far Seas] Missing biome plan.");
                p.Biomes.Validate();
                regions=new Landscape(p);
                api.Logger.Notification("[Far Seas] Registered {0} terrestrial biomes",BiomeCatalog.All.Count);
            }
            if(p.Terrain!=null)TerrainLayers.Install(api,maps,p);
            api.Logger.Notification("[Far Seas] Continental shelves active. Seed {0}, variant {1}, grouping {2}",p.Seed,p.Variant,p.Grouping);
        },"standard");
    }

    sealed class Shelves(Continental model,MapLayerBase source,List<XZ> forced,int step)
        : MapLayerBase(model.Seed)
    {
        public override int[] GenLayer(int x,int z,int width,int height)
        {
            var data=source.GenLayer(x,z,width,height);
            for(int j=0;j<height;j++)
            for(int i=0;i<width;i++){
                int k=j*width+i;
                data[k]=model.Ocean((x+i)*step,(z+j)*step,data[k]);
            }
            // Preserve land that vanilla requests for spawn and story sites.
            foreach(var site in forced){
                int i=site.X-x,j=site.Z-z;
                if((uint)i<width && (uint)j<height)data[j*width+i]=0;
            }
            return data;
        }
    }
}
