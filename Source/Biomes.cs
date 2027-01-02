using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace FarSeas;

public sealed record Biome(string Code,string Name,int Color,int ReliefMeters,int Rain,int Forest,int Shrubs);

public static class BiomeCatalog
{
    // Color and relief are the medians from tools/biomes/collect.py. Rain,
    // tree density and shrub density are design values on the game's byte scale.
    public static IReadOnlyList<Biome> All {get;}=Array.AsReadOnly(new Biome[]{
        new("rainforest","Lowland rainforest",0x17270b,120,240,240,165),
        new("dryforest","Tropical dry forest",0x383d1d,259,121,147,131),
        new("pineoak","Tropical pine and oak forest",0x273412,1187,156,176,93),
        new("broadleaf","Temperate mixed forest",0x1e2c0e,884,172,189,128),
        new("conifer","Temperate conifer forest",0x202b10,1973,159,205,71),
        new("taiga","Boreal forest",0x1a240c,149,137,182,92),
        new("savanna","Tropical savanna",0x59462b,520,93,39,75),
        new("prairie","Temperate grassland",0x4e492c,175,116,14,40),
        new("floodplain","Flooded grassland",0x323c19,18,215,31,126),
        new("highmeadow","Montane grassland",0x5b462b,1367,119,11,60),
        new("tundra","Tundra",0x313218,278,84,4,62),
        new("mediterranean","Mediterranean woodland",0x3b3d1e,1244,104,89,145),
        new("desert","Hot desert",0x8d7764,467,16,0,9),
        new("mangrove","Mangrove coast",0x3c3f27,17,235,184,176),
        new("colddesert","Cold desert",0x786646,857,23,0,19),
        new("icecap","Polar ice sheet",0xf0f0f4,1120,73,0,0),
        new("cloudforest","Montane cloud forest",0x1b260c,2478,244,220,151),
        new("wetforest","Temperate rainforest",0x19200b,1219,228,227,161),
        new("steppe","Dry steppe",0x625437,353,61,6,54),
        new("alpine","Alpine rock and ice",0xc8ccce,2208,163,0,2),
        new("bog","Peat bog",0x1f240e,66,207,46,121),
        new("saltpan","Salt pan",0xbbb4a5,31,7,0,1),
        new("dunes","Dune sea",0xa69574,129,10,0,3),
        new("thornscrub","Dry thorn scrub",0x735739,503,54,18,129)
    });
    static readonly Dictionary<string,Biome> catalog=All.ToDictionary(b=>b.Code);
    public static Biome Get(string code)=>catalog[code];
}

// Save the surveyed biome IDs once. The code table makes them independent
// of catalog ordering. The uncompressed grid is shared by generation threads.
public sealed class BiomePlan
{
    internal const int Grid=1000;
    internal const int FlowGrid=2*Grid;
    public byte[] Packed {get;set;}
    public string[] Codes {get;set;}
    internal byte[] Cells;
    internal byte[] Shelter;
    internal byte[] Flow;
    internal Biome[] Profiles;

    internal void Validate()
    {
        if(Codes==null || Packed==null || Codes.Length==0 || Codes.Length>255)
            throw new ArgumentException("[Far Seas] Invalid biome plan. Use the generated continental.json.");
        Profiles=Codes.Select(BiomeCatalog.Get).ToArray();
        using var stream=new System.IO.MemoryStream(Packed);
        using var zip=new System.IO.Compression.ZLibStream(stream,System.IO.Compression.CompressionMode.Decompress);
        Cells=new byte[Grid*Grid];
        zip.ReadExactly(Cells);
        Shelter=new byte[Grid*Grid];
        Flow=new byte[FlowGrid*FlowGrid];
        zip.ReadExactly(Shelter);
        zip.ReadExactly(Flow);
        if(zip.ReadByte()!=-1 || Cells.Any(i=>i>=Profiles.Length))
            throw new ArgumentException("[Far Seas] Invalid biome grid.");
    }
}

internal sealed partial class Landscape
{
    internal readonly record struct Site(Biome Type,double Rain,double Forest,double Shrubs,double Shadow,double Height);
    readonly record struct Region(Biome Type,double Rain,double Forest,double Shrubs,double HillFactor,double Dunes);

    Region Zone(double x,double z)
    {
        const int n=BiomePlan.Grid;
        var plan=map.Biomes;
        // Displace the survey grid at two finer scales, then blend all four
        // neighbors so a border cannot cause a sudden jump in hill height.
        double u=Clamp(x*n/map.Size-.5+.38*N(x/9100,z/9100,60)+.14*N(x/2200,z/2200,61),0,n-1.001);
        double v=Clamp(z*n/map.Size-.5+.38*N(x/9100,z/9100,62)+.14*N(x/2200,z/2200,63),0,n-1.001);
        int k=(int)v*n+(int)u;
        double a=u-(int)u,b=v-(int)v;
        var cells=plan.Cells;
        var type=plan.Profiles[cells[k+(a>=.5?1:0)+(b>=.5?n:0)]];
        double rain=0,forest=0,shrubs=0,relief=0,dunes=0;
        void Add(int i,double w)
        {
            var t=plan.Profiles[cells[i]];
            rain+=t.Rain*w;forest+=t.Forest*w;shrubs+=t.Shrubs*w;relief+=t.ReliefMeters*w;
            if(t.Code=="dunes")dunes+=w;
        }
        if(cells[k]==cells[k+1] && cells[k]==cells[k+n] && cells[k]==cells[k+n+1])Add(k,1);
        else{
            Add(k,(1-a)*(1-b));Add(k+1,a*(1-b));
            Add(k+n,(1-a)*b);Add(k+n+1,a*b);
        }
        return new(type,rain,forest,shrubs,Clamp(Sqrt(relief/660),.25,1.45),dunes);
    }

    internal (double moisture,double ridge) Climate(double x,double z)
    {
        double moisture=.32*N(x/settings.BiomeScale,z/settings.BiomeScale,20)-.70*Shadow(x,z);
        return (moisture,Belt(x,z));
    }

    // Interpolate the rain deficit carried over the terrain by the survey.
    double Shadow(double x,double z)
    {
        const int n=BiomePlan.Grid;
        double u=Clamp(x*n/map.Size-.5,0,n-1.001),v=Clamp(z*n/map.Size-.5,0,n-1.001);
        int k=(int)v*n+(int)u;
        double a=u-(int)u,b=v-(int)v;
        byte[] s=map.Biomes.Shelter;
        return (((1-a)*s[k]+a*s[k+1])*(1-b)+((1-a)*s[k+n]+a*s[k+n+1])*b-127)/127;
    }

    internal Site Habitat(double x,double z)
    {
        double coast=map.Height(x/map.Size,z/map.Size),belt=Belt(x,z);
        if(coast<-.08)return new(null,180,0,0,0,3);
        var zone=Zone(x,z);
        double h=Ground(x,z,coast,belt,zone);
        double lat=Abs(2*z/map.Size-1);
        double local=N(x/17500,z/17500,30);
        double shadow=Shadow(x,z);
        double weather=N(x/settings.BiomeScale,z/settings.BiomeScale,20);
        double rain=zone.Rain+21*weather+13*local-54*shadow;
        double trees=zone.Forest,shrubs=zone.Shrubs;
        Biome type=zone.Type;
        void Fringe(string code,double amount)
        {
            if(amount<=0)return;
            var next=BiomeCatalog.Get(code);
            if(amount>.5)type=next;
            rain+=amount*(next.Rain-rain);
            trees+=amount*(next.Forest-trees);
            shrubs+=amount*(next.Shrubs-shrubs);
        }
        if(lat<.73){
            double lee=Smooth(.57,.93,shadow-.10*weather-.08*local)*(1-Smooth(155,235,zone.Rain));
            Fringe(lat<.43?"desert":"colddesert",lee);
            double flat=1-Smooth(5,16,h);
            double wet=Smooth(108,170,rain);
            if(lat<.33)Fringe("mangrove",wet*(1-Smooth(.025,.13,coast))*flat);
            Fringe(lat<.47?"floodplain":"bog",wet*flat*Smooth(.07,.34,coast)*Smooth(-.2,.36,local));
            Fringe("saltpan",flat*(1-Smooth(24,54,rain))*Smooth(.24,.63,local));
        }
        double high=Smooth(130,170,h+local*14);
        Fringe(lat<.33 && rain>158?"cloudforest":"highmeadow",high);
        Fringe("alpine",Smooth(173,213,h+lat*40));
        Fringe("tundra",Smooth(.815,.89,lat+local*.022));
        Fringe("icecap",Smooth(.89,.95,lat+local*.014));
        double density=Clamp(trees/60,.06,1);
        trees+=density*(48*N(x/9600,z/9600,23)+28*N(x/2680,z/2680,24)+22*N(x/820,z/820,25)
            +.35*(rain-zone.Rain));
        shrubs+=Clamp(shrubs/50,.04,1)*(45*N(x/5200,z/5200,26)+24*N(x/510,z/510,27));
        return new(type,Clamp(rain,4,250),Clamp(trees,0,255),Clamp(shrubs,0,235),shadow,h);
    }
}
