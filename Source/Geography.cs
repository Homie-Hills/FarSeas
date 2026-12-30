using System;
using System.Linq;
using static System.Math;

namespace FarSeas;

// All horizontal distances use blocks relative to the map centre. The preview
// and the server compile this same file. No tile cache or generation order.
public sealed class Preset
{
    public int Seed {get;set;}
    public int Size {get;set;}
    public int? ContinentCount {get;set;}
    public int? IslandCount {get;set;}
    public int AverageOceanGap {get;set;}
    internal Body[] Active;
    internal (int next,double gap)[] Crossings;
    internal double MeanGap => Active.Length < 2 ? 0 : Crossings.Average(r=>r.gap);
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
        if (Bodies.Any(b=>b==null)) throw new ArgumentException("Empty body definition.");
        var main=Bodies.Where(b=>!b.Island).ToArray();
        var small=Bodies.Where(b=>b.Island).ToArray();
        int c=ContinentCount??main.Length, i=IslandCount??small.Length;
        if (c<1 || c>100 || i<0 || i>100-c || main.Length==0)
            throw new ArgumentException("Choose at least one continent, zero or more islands and at most 100 total. Supply a mainland template.");
        if (AverageOceanGap<0 || (AverageOceanGap>0 && c+i==1))
            throw new ArgumentException("AverageOceanGap must be zero (automatic) or positive with at least two landmasses.");
        Active=Enumerable.Range(0,c).Select(k=>k<main.Length?main[k].Copy():Extra(k,false))
            .Concat(Enumerable.Range(0,i).Select(k=>k<small.Length?small[k].Copy():Extra(k,true))).ToArray();
        if(Active.Select(b=>b.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Active.Length)
            throw new ArgumentException("Give each active landmass a unique name.");
        foreach(var b in Active) b.Prepare(this);
        if (AverageOceanGap>0 || c>main.Length || i>small.Length) Arrange();
        Crossings=Measure();
        if (Coast(0,0) < 5000) throw new ArgumentException("Move a continent over the spawn area.");
    }

    Body Extra(int index,bool island)
    {
        int key=Seed+(island?17011:29009);
        double Pick(int salt)=>RandomAt(index,salt,key);
        int width=(int)((island?64000:850000)*(.55+.65*Pick(1)));
        return new Body { Island=island, Name=(island?"Island ":"Continent ")+(index+1),
            Width=width, Length=(int)(width*(.55+.65*Pick(2))),
            Tilt=(int)(180*Pick(3)), Shape=(int)(1000000*Pick(4)) };
    }

    // Place the first continent at spawn. Spread the rest by seeded farthest-point
    // sampling, then adjust the spacing without changing relative directions.
    void Arrange()
    {
        int n=Active.Length;
        var x=new double[n]; var z=new double[n];
        var nearest=Enumerable.Repeat(double.MaxValue,n).ToArray();
        for(int i=1;i<n;i++){
            double best=-1;
            for(int j=0;j<512;j++){
                double u=2*RandomAt(i,j,Seed+199)-1, v=2*RandomAt(i,j,Seed+271)-1;
                double d=double.MaxValue;
                for(int k=0;k<i;k++){
                    double dx=u-x[k],dz=v-z[k];
                    d=Min(d,dx*dx+dz*dz);
                }
                if(d>best){best=d;x[i]=u;z[i]=v;}
            }
            for(int k=0;k<i;k++){
                double dx=x[i]-x[k],dz=z[i]-z[k],d=Sqrt(dx*dx+dz*dz);
                nearest[i]=Min(nearest[i],d); nearest[k]=Min(nearest[k],d);
            }
        }
        var radii=Active.Select(b=>b.Extent).ToArray();
        // Keep disjoint enclosing circles. Only shrink a shape when necessary.
        double maxSpread=Size/2.0-4096;
        for(int i=1;i<n;i++){
            double edge=Max(Abs(x[i]),Abs(z[i]));
            maxSpread=Min(maxSpread,Max((Size/2.0-4096-radii[i])/edge,
                (Size/2.0-4096)/(edge+.46*nearest[i])));
        }
        double Place(double spread){
            for(int i=0;i<n;i++){
                var b=Active[i];
                b.X=(int)Round(x[i]*spread); b.Z=(int)Round(z[i]*spread);
                b.Prepare(this,Min(1,.46*nearest[i]*spread/radii[i]));
            }
            return Measure().Average(r=>r.gap);
        }
        double high=maxSpread,low=0;
        if(high<=0) throw new ArgumentException("World too small for automatic placement.");
        double limit=Place(high);
        if(AverageOceanGap==0)return;
        if(AverageOceanGap>limit+1)
            throw new ArgumentException($"AverageOceanGap exceeds the layout maximum of {(int)limit} blocks. Reduce the gap or increase Size.");
        for(int j=0;j<20;j++){
            double mid=(low+high)/2;
            double gap=Place(mid);
            if(Abs(gap-AverageOceanGap)<Max(5,AverageOceanGap*.0005))return;
            if(gap<AverageOceanGap)low=mid;else high=mid;
        }
        if(Abs(Place(high)-AverageOceanGap)>Max(50,AverageOceanGap*.01))
            throw new ArgumentException("Cannot fit the requested spacing. Try another AverageOceanGap.");
    }

    // Measure each pair along its center line, from the outermost sampled
    // shoreline of one body to the other. Each body contributes one minimum.
    (int next,double gap)[] Measure()
    {
        var result=Enumerable.Repeat((next:-1,gap:double.MaxValue),Active.Length).ToArray();
        for(int i=0;i<Active.Length;i++)
        for(int j=0;j<i;j++){
            var a=Active[i]; var b=Active[j];
            double dx=(double)b.X-a.X,dz=(double)b.Z-a.Z,d=Sqrt(dx*dx+dz*dz);
            if(d==0)throw new ArgumentException("Coincident centers: "+a.Name+" and "+b.Name);
            if(d-a.Extent-b.Extent>=Max(result[i].gap,result[j].gap))continue;
            double gap=Max(0,d-a.Reach(dx/d,dz/d)-b.Reach(-dx/d,-dz/d));
            if(gap<result[i].gap)result[i]=(j,gap);
            if(gap<result[j].gap)result[j]=(i,gap);
        }
        return result;
    }

    // Positive inland. Far from shore only the sign of the result matters.
    public double Coast(double x, double z)
    {
        double d = -1e8;
        foreach (var b in Active) d = Max(d, b.Shore(x,z));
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
    internal double Extent {get;private set;}
    internal Body Copy() => (Body)MemberwiseClone();

    public void Prepare(Preset p,double factor=1)
    {
        c=Cos(Tilt*PI/180); s=Sin(Tilt*PI/180);
        double scale=factor*(Island ? p.IslandScale : p.ContinentScale)/2;
        a=Width*scale; b=Length*scale;
        r=Min(a,b); rough=p.Ruggedness; limit=Max(a,b)*2.1;
        if (r<500 || string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("Invalid or too small landmass: "+Name+". Check scale and ocean spacing.");
        Extent=limit;
        key=p.Seed+Shape*893;
        phase=Preset.RandomAt(Shape,9,key)*2*PI;
        if(Parts!=null){
            pieces=new Body[Parts.Length];
            for(int i=0;i<Parts.Length;i++){
                var m=Parts[i];
                if(m==null || m.Length!=6) throw new ArgumentException("Invalid Parts row in "+Name);
                var sub=new Body {Name=Name,Island=Island,X=X+(int)Round(m[0]*scale*2),
                    Z=Z+(int)Round(m[1]*scale*2),Width=Abs(m[2]),Length=m[3],Tilt=m[4],Shape=m[5]};
                sub.Prepare(p,factor);
                pieces[i]=sub;
                double dx=sub.X-X,dz=sub.Z-Z;
                if(m[2]>0)Extent=Max(Extent,Sqrt(dx*dx+dz*dz)+sub.Extent);
            }
        }
    }

    internal double Reach(double dx,double dz)
    {
        double step=Extent/256;
        double t=Extent;
        for(int i=0;i<256 && Shore(X+dx*t,Z+dz*t)<=0;i++)t-=step;
        for(int i=0;i<12;i++){
            step/=2;
            if(Shore(X+dx*(t+step),Z+dz*(t+step))>0)t+=step;
        }
        return t;
    }

    public double Shore(double x, double z)
    {
        if(Abs(x-X)>Extent || Abs(z-Z)>Extent)return -1e8;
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
