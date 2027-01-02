using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using static System.Math;

namespace FarSeas;

static partial class Vanilla
{
    // Regional prediction, not a chunk render. Center on the expected
    // Cylinder World landfall so the same view is useful for playtesting.
    static void TerrainPreview(string path,Continental model)
    {
        var field=new Landscape(model);
        int step=Min(128,model.Size/(N*2));
        int west=model.Size/2-N/2*step;
        int north=(int)Round(model.Size*(Hemisphere(model)=="north"?.25725:.74275))-N/2*step;
        var heights=new double[N*N];
        var canopy=new double[N*N];
        var rain=new double[N*N];
        Parallel.For(0,N,new ParallelOptions{MaxDegreeOfParallelism=8},j=>{
            for(int i=0;i<N;i++){
                int k=j*N+i,x=west+i*step,z=north+j*step;
                double coast=model.Height(x/(double)model.Size,z/(double)model.Size);
                if(coast<0){heights[k]=-10+20*coast;continue;}
                if(model.Terrain.RegionalBiomes){
                    var site=field.Habitat(x,z);
                    heights[k]=site.Height;
                    canopy[k]=site.Forest;
                    rain[k]=site.Rain;
                    continue;
                }
                heights[k]=field.Elevation(x,z);
                canopy[k]=field.Forest(x,z);
                rain[k]=field.Rain(x,z);
            }
        });
        // Negative continental noise has no bathymetric meaning. Tint open
        // water by distance to shore instead of showing noise cutoffs.
        var distance=new int[N*N];
        for(int k=0;k<distance.Length;k++){
            if(heights[k]>=0)continue;
            int d=300;
            if(k%N>0)d=Min(d,distance[k-1]+3);
            if(k>=N)d=Min(d,distance[k-N]+3);
            if(k>=N && k%N>0)d=Min(d,distance[k-N-1]+4);
            if(k>=N && k%N<N-1)d=Min(d,distance[k-N+1]+4);
            distance[k]=d;
        }
        for(int k=distance.Length-1;k>=0;k--){
            int d=distance[k];
            if(k%N<N-1)d=Min(d,distance[k+1]+3);
            if(k<N*N-N)d=Min(d,distance[k+N]+3);
            if(k<N*N-N && k%N<N-1)d=Min(d,distance[k+N+1]+4);
            if(k<N*N-N && k%N>0)d=Min(d,distance[k+N-1]+4);
            distance[k]=d;
        }
        int land=0,high=0,fields=0,forest=0,peak=0;
        var pixels=new byte[N*(3*N+1)];
        for(int k=0;k<heights.Length;k++){
            double h=heights[k];
            int x=k%N,z=k/N;
            double shade=1;
            int color;
            if(h<0)color=Mix(0x68b7bb,0x103d55,1-Exp(-distance[k]/82.0));
            else{
                land++;
                if(h>=140)high++;
                if(h<28 && canopy[k]<35)fields++;
                if(canopy[k]>180 && h<120)forest++;
                if(h>heights[peak])peak=k;
                double dx=(Max(0,heights[k+(x==N-1?0:1)])-Max(0,heights[k-(x==0?0:1)]))/step;
                double dz=(Max(0,heights[k+(z==N-1?0:N)])-Max(0,heights[k-(z==0?0:N)]))/step;
                shade=Clamp((1+.95*dx+1.35*dz)/Sqrt(1+2.2*(dx*dx+dz*dz)),.46,1.36);
                color=Mix(0xe8c288,0xb4c879,(rain[k]-30)/110);
                color=Mix(color,0x265e49,canopy[k]/225);
                color=Mix(color,0x93816c,(h-52)/87);
                color=Mix(color,0xf8fbfc,(h-134)/72);
                color=Mix(0xe5d7a1,color,h/7);
            }
            for(int b=0;b<3;b++)
                pixels[3*k+z+1+b]=(byte)Clamp(((color>>(16-8*b))&255)*shade,0,255);
        }
        File.WriteAllBytes(Path.Combine(path,"Terrain.png"),Survey.Png(N,N,pixels));
        var summary=new {model.Seed,west,north,step,width=N*step,landSamples=land,
            highReliefSamples=high,openLowlandSamples=fields,woodedSamples=forest,
            peakX=west+peak%N*step,peakZ=north+peak/N*step,peakAboveSea=(int)Round(heights[peak])};
        File.WriteAllText(Path.Combine(path,"Terrain.json"),JsonSerializer.Serialize(summary,Json));
    }

    static int Mix(int a,int b,double t)
    {
        t=Clamp(t,0,1);
        int result=0;
        for(int shift=0;shift<=16;shift+=8)
            result|=(int)Round(((a>>shift)&255)*(1-t)+((b>>shift)&255)*t)<<shift;
        return result;
    }
}
