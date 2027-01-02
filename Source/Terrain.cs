using System;
using static System.Math;

namespace FarSeas;

public sealed class TerrainSettings
{
    public const int WorldHeight=512;
    public bool RegionalBiomes {get;set;}
    public int BiomeScale {get;set;}=32000;
    public int RangeScale {get;set;}=72000;
    public double Relief {get;set;}=1;

    public void Validate()
    {
        if(BiomeScale<2000 || BiomeScale>500000 || RangeScale<8000 || RangeScale>500000 ||
            !(Relief>=.25 && Relief<=1.25))
            throw new ArgumentException("BiomeScale must be 2000–500000, RangeScale 8000–500000 and Relief 0.25–1.25.");
    }
}

// Coordinates are absolute blocks. Keep every field independent of region
// boundaries, generation order and the game's shared random number stream.
internal sealed partial class Landscape(Continental map)
{
    readonly TerrainSettings settings=map.Terrain;
    readonly int key=unchecked(map.Seed*1566083941+map.Variant*19349663);

    double N(double x,double z,int salt)=>Continental.Noise(x,z,unchecked(key+salt));

    static double Smooth(double low,double high,double v)
    {
        double t=Clamp((v-low)/(high-low),0,1);
        return t*t*(3-2*t);
    }

    // The low contours of a warped field form long, curved mountain belts.
    // A second field breaks up closed rings and leaves broad stable lowlands.
    internal double Belt(double x,double z)
    {
        double u=x/settings.RangeScale,v=z/settings.RangeScale;
        double a=u+.11*N(1.6*u,1.6*v,1)+.018*N(6*u,6*v,2);
        double b=v+.11*N(1.6*u,1.6*v,3)+.018*N(6*u,6*v,4);
        double fold=Abs(N(a,b,5));
        if(settings.RegionalBiomes){
            double width=.46+.10*N(2.3*u,2.3*v,74);
            return (1-Smooth(.015,width,fold))*Smooth(-.54,.17,N(.82*u,.82*v,6));
        }
        return (1-Smooth(.02,.44,fold))*Smooth(-.48,.18,N(.82*u,.82*v,6));
    }

    // Expected ground elevation relative to sea level, before local noise,
    // caves and the ocean depression are applied.
    internal double Elevation(double x,double z)
        =>Ground(x,z,map.Height(x/map.Size,z/map.Size),Belt(x,z),settings.RegionalBiomes?Zone(x,z):default);

    double Ground(double x,double z,double coast,double belt,Region zone)
    {
        if(coast<-.08)return 3;
        double inland=Smooth(-.08,.36,coast);
        double uplands=Smooth(-.15,.72,N(x/20000,z/20000,7));
        double plain=11+10*N(x/12200,z/12200,8)+4*N(x/3600,z/3600,9);
        double hills=uplands*(26+17*N(x/4900,z/4900,10)+8*N(x/1650,z/1650,11));
        if(settings.RegionalBiomes){
            hills*=zone.HillFactor;
            plain+=zone.Dunes*5*Sin(x/78+z/241+3*N(x/1300,z/1300,44));
        }
        if(settings.RegionalBiomes){
            var p=Massif(x,z);
            double cut=Incision(x,z);
            double summit=belt*p*(1-cut);
            double height=plain+settings.Relief*(hills*(1-.65*cut)+summit);
            return Clamp(4+inland*(height-4),-5,258);
        }
        double u=x+510*N(x/5200,z/5200,12)+95*N(x/1200,z/1200,13);
        double v=z+510*N(x/5200,z/5200,14)+95*N(x/1200,z/1200,15);
        // Wide valley floors cut across the range. Branching ridges add
        // smaller peaks and saddles without raising the entire belt equally.
        double valley=Smooth(.025,.34,Abs(N(u/8700,v/8700,16)));
        double crest=1-Min(1,Abs(N(u/3000,v/3000,17)));
        double spur=1-Min(1,Abs(N(u/960,v/960,18)));
        double peaks=belt*(26+valley*(62+89*crest+39*spur+24*N(u/5400,v/5400,19)));
        double h=plain+settings.Relief*(hills+peaks);
        return Clamp(4+inland*(h-4),-5,258);
    }

    // Coarse topography for flow routing. The smaller spurs below are
    // deliberately excluded so a local outcrop cannot divert a whole basin.
    internal double Backbone(double x,double z)=>
        130+44*N(x/37000,z/37000,70)+28*N(x/14500,z/14500,71);

    double Massif(double x,double z)
    {
        double u=x+910*N(x/8800,z/8800,12)+115*N(x/1300,z/1300,13);
        double v=z+910*N(x/8800,z/8800,14)+115*N(x/1300,z/1300,15);
        double rugged=Smooth(-.75,.45,N(x/26000,z/26000,72));
        double crest=1-Abs(N(u/7200,v/7200,17));
        double ribs=1-Abs(N(u/2430,v/2430,18));
        double crags=1-Abs(N(u/790,v/790,19));
        return Backbone(x,z)+(.42+.58*rugged)*(65*crest+38*ribs*crest+19*crags*ribs-19);
    }

    // A flow byte encodes an outgoing D8 direction and upstream area class.
    // Blend cuts by their strongest influence at confluences. A shared warp
    // bends the thalwegs without disconnecting adjacent segments.
    double Incision(double x,double z)
    {
        const int n=BiomePlan.FlowGrid;
        double u=x*n/map.Size-.5+.28*N(x/5450,z/5450,75)+.072*N(x/1180,z/1180,76);
        double v=z*n/map.Size-.5+.28*N(x/5450,z/5450,77)+.072*N(x/1180,z/1180,78);
        int i=(int)Round(u),j=(int)Round(v);
        if(i<3 || j<3 || i>=n-3 || j>=n-3)return 0;
        double broad=Smooth(-.65,.65,N(x/34500,z/34500,79));
        double depth=.44+.44*Smooth(-.67,.59,N(x/21700,z/21700,80));
        double best=0;
        for(int dz=-2;dz<=2;dz++)
        for(int dx=-2;dx<=2;dx++){
            int cell=map.Biomes.Flow[(j+dz)*n+i+dx];
            if(cell==0)continue;
            int a=FlowX[cell&7],b=FlowZ[cell&7];
            double px=u-i-dx,pz=v-j-dz;
            double t=Clamp((px*a+pz*b)/(a*a+b*b),0,1);
            px-=t*a;pz-=t*b;
            double size=(cell>>3)/31.0;
            double width=.25+size*(.63+.58*broad);
            double d2=px*px+pz*pz;
            if(d2>=width*width)continue;
            double r=Sqrt(d2)/width;
            double profile=(1-broad)*(1-r)+broad*(1-Smooth(.26,1,r));
            best=Max(best,(.18+.82*size)*profile);
        }
        return best*depth;
    }
    internal static readonly int[] FlowX={1,1,0,-1,-1,-1,0,1};
    internal static readonly int[] FlowZ={0,1,1,1,0,-1,-1,-1};

    // Broad moisture zones with prevailing westerlies. Windward slopes
    // receive extra rain and the lee side is drier. Preserve latitude and
    // geological activity in the original climate layer.
    internal double Rain(double x,double z)
    {
        if(settings.RegionalBiomes)return Habitat(x,z).Rain;
        double u=x/settings.BiomeScale,v=z/settings.BiomeScale;
        double rain=132+119*N(u,v,20)+36*N(u*2.7,v*2.7,21)+12*N(u*9,v*9,22);
        double offset=settings.RangeScale*.075;
        return Clamp(rain+63*(Belt(x+offset,z)-Belt(x-offset,z)),4,250);
    }

    internal double Forest(double x,double z)
    {
        if(settings.RegionalBiomes)return Habitat(x,z).Forest;
        double u=x/settings.BiomeScale,v=z/settings.BiomeScale;
        double woods=(Rain(x,z)-111)*1.42+75+119*N(u*1.5,v*1.5,23)
            +39*N(u*6,v*6,24)+21*N(x/820,z/820,25);
        return Clamp(woods,0,255);
    }

    internal double Shrubs(double x,double z)=>
        settings.RegionalBiomes?Habitat(x,z).Shrubs:
        Clamp(36+.39*Rain(x,z)+88*N(x/5200,z/5200,26)+26*N(x/510,z/510,27),0,235);
}
