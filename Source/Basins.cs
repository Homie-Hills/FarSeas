using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static System.Math;

namespace FarSeas;

static partial class Vanilla
{
    // Largest unbroken square of ocean in the survey. This excludes even
    // sub-threshold islands, unlike the component count and mean crossing.
    static (int width,int x,int z) OpenSquare(byte[] cells,int n)
    {
        int[] row=new int[n+1];
        (int width,int x,int z) best=default;
        for(int z=0;z<n;z++){
            int prev=0;
            for(int x=0;x<n;x++){
                int up=row[x+1];
                int w=row[x+1]=cells[z*n+x]!=0?0:1+Min(prev,Min(row[x],up));
                if(w>best.width)best=(w,x+1-w,z+1-w);
                prev=up;
            }
        }
        return best;
    }

    // Check existing land near vanilla and Cylinder World 1.1.2 default
    // temperate spawns. Never paint a spawn island or move a continent.
    static double Inland(Continental c,double z)
    {
        double delta=Min(.008,3600.0/c.Size);
        double value=c.Height(.5,z);
        if(value<.14)return value;
        for(int j=-1;j<=1;j++)
        for(int i=-1;i<=1;i++)value=Min(value,c.Height(.5+i*delta,z+j*delta));
        return value;
    }
    static string Hemisphere(Continental c)=>Inland(c,.25725)>=.14?"north":"south";

    static Result Probe(Continental c,int n,byte[] vanilla,Request r)
    {
        var grid=new byte[n*n];
        var xy=Enumerable.Range(0,n).Select(i=>32*(int)((i+.5)*c.Size/n/32)).ToArray();
        for(int z=0;z<n;z++)
        for(int x=0;x<n;x++){
            int k=z*n+x;
            int native=vanilla==null?128:vanilla[k]==1?0:255;
            if(c.Ocean(xy[x],xy[z],native)<128)grid[k]=1;
        }
        return Measure(grid,5f,(float)Round(1-r.OceanFraction,4),n);
    }

    static double Rate(Request r,Result m,int n)
    {
        double land=m.Cells.Count(v=>v!=0)/(double)(n*n);
        double clear=OpenSquare(m.Cells,n).width/(double)n;
        var areas=m.Bodies.Select(b=>b.Area/1e6).OrderDescending().Take(6).ToArray();
        if(areas.Length==0)return 1000;
        // Prefer distinct major landmasses, large open water, and coherent
        // interiors. Counts are soft targets and never dictate positions.
        double score=30*Abs(1-land-r.OceanFraction)+14*Max(0,r.BasinWidth-clear)
             +6*Max(0,areas[0]-.40*land)+5*Max(0,.68*land-areas.Sum())
             +7*Max(0,.19*land-areas[0])+9*Max(0,.062*land-areas.ElementAtOrDefault(3))
             +1.4*Abs(m.Continents-r.ContinentCount)/(double)Max(5,r.ContinentCount)
             +1.35*Abs(m.Islands-r.IslandCount)/(double)Max(15,r.IslandCount)
             +(m.SpawnArea<3000?.5:0);
        if(r.AverageOceanGap>0 && n==N)
            score+=Min(2,Abs(Gap(m,r.Size)-r.AverageOceanGap)/r.AverageOceanGap);
        return score;
    }

    static void SelectContinental(string path,Request r,int seed)
    {
        if(!(r.OceanFraction>=.5 && r.OceanFraction<=.95 && r.BasinWidth>=0 && r.BasinWidth<=.6 && r.Grouping>=0 && r.Grouping<=1))
            throw new ArgumentException("OceanFraction must be 0.5–0.95 and BasinWidth 0–0.6 and Grouping 0–1.");
        var models=new List<Continental>();
        double freq=Clamp(9*Sqrt(r.ContinentCount/25.0),3,15);
        double detail=Clamp(.5+.19*Sqrt(r.IslandCount/60.0),.45,.83);
        for(int k=0;k<85000 && models.Count<768;k++){
            var c=new Continental{Seed=seed,Size=r.Size,Variant=k,Grouping=r.Grouping,
                Frequency=freq*(.83+.72*Preset.RandomAt(k,19,seed)),
                Threshold=.31+(r.OceanFraction-.735)*3.3+.22*(Preset.RandomAt(k,71,seed)-.5),
                Detail=detail+.16*(Preset.RandomAt(k,7,seed)-.5)};
            if(Inland(c,.5)>=.14 && Max(Inland(c,.25725),Inland(c,.74275))>=.14)models.Add(c);
        }
        if(models.Count==0)throw new InvalidOperationException("No inland starts found for this seed.");
        const int coarse=250;
        var opts=new ParallelOptions{ MaxDegreeOfParallelism=Min(Environment.ProcessorCount,8) };
        var ranks=new double[models.Count];
        Parallel.For(0,models.Count,opts,i=>ranks[i]=Rate(r,Probe(models[i],coarse,null,r),coarse));
        var top=Enumerable.Range(0,models.Count).OrderBy(i=>ranks[i]).Take(36).ToArray();
        var native=Sample(r.Size,seed,5f,(float)Round(1-r.OceanFraction,4));
        var results=new Result[top.Length];
        Parallel.For(0,top.Length,opts,j=>{
            int i=top[j];
            results[j]=Probe(models[i],N,native,r);
            ranks[i]=Rate(r,results[j],N);
        });
        int pick=Enumerable.Range(0,top.Length).MinBy(j=>ranks[top[j]]);
        var selected=models[top[pick]];
        Write(path,r,seed,results[pick],selected);
        Console.WriteLine($"Continental survey, variant {selected.Variant}. Cylinder World hemisphere {Hemisphere(selected)}.");
    }
}
