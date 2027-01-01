using System;
using System.Runtime.CompilerServices;
using static System.Math;

namespace FarSeas;

// Shared by the offline survey and server. The only spatial inputs are
// normalized world coordinates. There are no individual landmass definitions.
public sealed class Continental
{
    public int Seed {get;set;}
    public int Size {get;set;}
    public int Variant {get;set;}
    public double Frequency {get;set;}
    public double Threshold {get;set;}
    public double Detail {get;set;}
    public double Grouping {get;set;}
    int Key => unchecked(Seed*16807+Variant*196613);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static double Corner(int i,int j,double x,double y,int seed)
    {
        double w=.5-x*x-y*y;
        if(w<=0)return 0;
        uint h=unchecked((uint)i*0x9e3779b9u ^ (uint)j*0x85ebca6bu ^ (uint)seed*0xc2b2ae35u);
        h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;
        if((h&0x80000000)!=0)x=-x;
        if((h&0x40000000)!=0)y=-y;
        if((h&0x20000000)!=0)(x,y)=(y,x);
        w*=w;
        return w*w*(x+.41421356*y);
    }

    static double Noise(double x,double y,int seed)
    {
        const double g=.2113248654051871;
        double skew=(x+y)*.3660254037844386;
        int i=(int)Floor(x+skew),j=(int)Floor(y+skew);
        double d=(i+j)*g;
        x+=d-i;y+=d-j;
        int a=x>y?1:0,b=1-a;
        return 88*(Corner(i,j,x,y,seed)+Corner(i+a,j+b,x-a+g,y-b+g,seed)
            +Corner(i+1,j+1,x-1+2*g,y-1+2*g,seed));
    }

    public double Height(double x,double z)
    {
        int k=Key;
        double edge=Min(Min(x,1-x),Min(z,1-z));
        if(edge<.008)return -4;
        // Warp the large-scale drainage divides before adding the finer
        // scales. Long peninsulas share their neighbors' broad shelf.
        double u=x+.033*Noise(2.2*x+37,2.2*z+11,k)+.009*Noise(9*x,9*z,k+1);
        double v=z+.033*Noise(2.2*x,2.2*z,k+2)+.009*Noise(9*x,9*z,k+3);
        double basin=Noise(1.8*u+14,1.8*v+17,k+4);
        double h=(.2+1.54*Grouping)*basin-2.4*Grouping*Max(0,-basin-.10)-Threshold;
        // Taper to deep ocean at the wrap and leave the spawn of polar ice
        // to the game or Cylinder World.
        h-=Pow(.038/edge,2.4);
        double f=Frequency;
        u=u*f+7.1; v=v*f+3.4;
        double power=1.1-.35*Grouping;
        for(int j=0;j<13 && f<Size/70.0;j++){
            h+=power*Noise(u,v,k+10+j);
            power*=j==0?.62:j==1?Detail:.57;
            if(Abs(h)>power*2.6+.08)break;
            (u,v)=(1.64*u-1.19*v,1.19*u+1.64*v);
            f*=2.026;
        }
        return h;
    }

    // The vanilla ocean value displaces a narrow coastal belt. Keep deep
    // water and continental interiors coherent across entire regions.
    public int Ocean(int x,int z,int native)
    {
        double h=Height(x/(double)Size,z/(double)Size);
        double t=Clamp(.5+(native/255.0-.5)*1.45-h/.054,0,1);
        return (int)Round(255*t*t*(3-2*t));
    }
}
