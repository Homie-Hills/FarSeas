using System;
using static System.Math;

namespace FarSeas;

// All horizontal distances use blocks relative to the map centre. The preview
// and the server compile this same file. No tile cache or generation order.
public sealed class Preset
{
    public int Seed {get;set;}
    public int Size {get;set;}
    public double ContinentScale {get;set;}
    public double IslandScale {get;set;}
    public double Ruggedness {get;set;}
    public double BasinChance {get;set;}
    public bool StarterBasin {get;set;}
    public Body[] Bodies {get;set;}

    public void Prepare()
    {
        if (Size < 1024 || Size % 1024 != 0 || !(ContinentScale > 0 && IslandScale > 0 &&
            Ruggedness >= 0 && Ruggedness <= 1.3 && BasinChance >= 0 && BasinChance <= 1)
            || Bodies == null || Bodies.Length == 0 || Bodies.Length > 100)
            throw new ArgumentException("Invalid Far Seas preset");
        foreach (var b in Bodies) b.Prepare(this);
        if (Coast(0,0) < 5000) throw new ArgumentException("Move a continent over the spawn area.");
    }

    // Positive inland. Far from shore only the sign of the result matters.
    public double Coast(double x, double z)
    {
        double d = -1e8;
        foreach (var b in Bodies) d = Max(d, b.Shore(x,z));
        return d;
    }

    public static double RandomAt(int x, int z, int key)
    {
        unchecked {
            uint a = (uint)x*0x9e3779b1u ^ (uint)z*0x85ebca77u ^ (uint)key*0xc2b2ae3du;
            a ^= a >> 16; a *= 0x7feb352du; a ^= a >> 15; a *= 0x846ca68bu;
            return (a ^ (a >> 16)) / 4294967296.0;
        }
    }

    public static double Noise(double x, double z, int key)
    {
        int i=(int)Floor(x), j=(int)Floor(z);
        x -= i; z -= j;
        x=x*x*(3-2*x); z=z*z*(3-2*z);
        double a=RandomAt(i,j,key), b=RandomAt(i+1,j,key);
        double c=RandomAt(i,j+1,key), d=RandomAt(i+1,j+1,key);
        return 2*((a+(b-a)*x)*(1-z)+(c+(d-c)*x)*z)-1;
    }

    // Origins are snapped to a 32-block chunk. Each basin fits its own
    // 8192-square cell even at maximum jitter, rotation and length.
    public Basin BasinAt(int x, int z)
    {
        if (StarterBasin && Abs(x) < 4096 && Abs(z) < 4096)
            return new Basin(1792,768,0,1,Seed);
        int i=(int)Floor((x+4096)/8192.0), j=(int)Floor((z+4096)/8192.0);
        if ((i==0 && j==0) || RandomAt(i,j,Seed+11)>=BasinChance) return default;
        int cx=i*8192+(int)(RandomAt(i,j,Seed+19)*3000-1500);
        int cz=j*8192+(int)(RandomAt(i,j,Seed+27)*3000-1500);
        if (Abs(x-cx)>2130 || Abs(z-cz)>2130 || Coast(cx,cz)<5000) return default;
        return new Basin(cx,cz,RandomAt(i,j,Seed+45)*2*PI,
            0.45+0.8*RandomAt(i,j,Seed+56), (int)(RandomAt(i,j,Seed+67)*1e9));
    }
}

public sealed class Body
{
    // Parts are offsets in blocks, followed by width, length, tilt and seed.
    // A negative width cuts a bay out of the combined footprint.
    public int[][] Parts {get;set;}
    Body[] pieces=Array.Empty<Body>();
    public string Name {get;set;}
    public int X {get;set;}
    public int Z {get;set;}
    public int Width {get;set;}
    public int Length {get;set;}
    public int Tilt {get;set;}
    public int Shape {get;set;}
    public bool Island {get;set;}
    double c,s,a,b,r,limit,phase,rough;
    int key;
    public double Radius => limit;

    public void Prepare(Preset p)
    {
        c=Cos(Tilt*PI/180); s=Sin(Tilt*PI/180);
        double scale=(Island ? p.IslandScale : p.ContinentScale)/2;
        a=Width*scale; b=Length*scale;
        r=Min(a,b); rough=p.Ruggedness; limit=Max(a,b)*2.1;
        if (r<500 || string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("Invalid body: "+Name);
        key=p.Seed+Shape*893;
        phase=Preset.RandomAt(Shape,9,key)*2*PI;
        if(Parts!=null){
            pieces=new Body[Parts.Length];
            for(int i=0;i<Parts.Length;i++){
                var m=Parts[i];
                var sub=new Body {Name=Name,Island=Island,X=X+(int)Round(m[0]*scale*2),
                    Z=Z+(int)Round(m[1]*scale*2),Width=Abs(m[2]),Length=m[3],Tilt=m[4],Shape=m[5]};
                sub.Prepare(p);
                pieces[i]=sub;
            }
        }
    }

    public double Shore(double x, double z)
    {
        double d=Core(x,z);
        for(int i=0;i<pieces.Length;i++){
            double q=pieces[i].Core(x,z);
            d=Parts[i][2]>0?Max(d,q):Min(d,-q);
        }
        return d;
    }

    double Core(double x,double z)
    {
        x-=X; z-=Z;
        if (Abs(x)>limit || Abs(z)>limit) return -1e8;
        double u=(x*c+z*s)/a, v=(z*c-x*s)/b;
        double q=Sqrt(u*u+v*v);
        if (q>=2.1) return -r;
        double t=Atan2(v,u);
        double edge=1-q+rough*(0.137*Sin(3*t+phase)+0.091*Cos(5*t-3*phase)+0.056*Sin(8*t+5*phase));
        // Rotate each octave to avoid lining up bays with the world axes.
        double f=2.8, amp=.224*rough;
        for (int n=0;n<13 && r/f>25;n++) {
            if (Abs(edge)>amp*2.6+1024/r) break;
            edge+=amp*Preset.Noise(u*f+19.3,v*f-27.2,key+n);
            (u,v)=(u*.8-v*.6,u*.6+v*.8);
            amp*=.61; f*=2.07;
        }
        return edge*r;
    }
}

public readonly struct Basin
{
    readonly double x,z,cos,sin,scale,phase;
    readonly int key;
    public Basin(int x,int z,double angle,double scale,int key)
    {
        this.x=x; this.z=z; cos=Cos(angle); sin=Sin(angle);
        this.scale=scale; this.key=key;
        phase=Preset.RandomAt(8,1,key)*PI*2;
    }

    public bool Near(int bx,int bz)
    {
        if (scale==0) return false;
        double u=(bx-x)*cos+(bz-z)*sin, v=(bz-z)*cos-(bx-x)*sin;
        return Abs(u)<1390*scale+150 && Abs(v)<490*scale+150;
    }

    // Positive inside water, negative along the bank. The shallow channel
    // intersects both lake beds, including when a basin is rotated.
    public double Depth(double bx,double bz)
    {
        double u=((bx-x)*cos+(bz-z)*sin)/scale;
        double v=((bz-z)*cos-(bx-x)*sin)/scale;
        double offset=42*Preset.Noise(u/140,v/140,key)+16*Preset.Noise(u/56,v/56,key+1)
            +5*Preset.Noise(u/15,v/15,key+2);
        double d1=310-Sqrt((u-850)*(u-850)+2.8*v*v)+offset;
        double d2=116-Sqrt((u+980)*(u+980)+1.3*v*v)+offset*.38;
        double d3=58-Sqrt((u+370)*(u+370)+1.7*(v+260)*(v+260))+offset*.21;
        double d=Max(d1,Max(d2,d3));
        double along=Clamp((u+980)/1830,0,1);
        double mid=Sin(PI*along)*(128*Sin(13*along+phase)+39*Sin(41*along-phase)+
            14*Sin(87*along+phase)+6*Preset.Noise(u/22,0,key));
        double w=5.5+2*Preset.Noise(u/98,1,key);
        double channel=Min(w-Abs(v-mid),Min(850-u,u+980));
        double dist=Max(d,channel)*scale;
        if(dist<=0) return dist;
        return Max(Clamp(1+d*scale*.064,0,18),Clamp(1+channel*scale*.48,0,4));
    }
}
