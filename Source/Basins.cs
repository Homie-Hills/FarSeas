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

    static double[] Widths(Result m,int size,int n)=>m.Bodies.Where(b=>b.Area>=3000)
        .OrderByDescending(b=>b.Area).Select(b=>(b.East-b.West+1)*(double)size/n).ToArray();

    static double Rate(Request r,Result m,int n)
    {
        double land=m.Cells.Count(v=>v!=0)/(double)(n*n);
        double clear=OpenSquare(m.Cells,n).width/(double)n;
        var areas=m.Bodies.Select(b=>b.Area/1e6).OrderDescending().Take(6).ToArray();
        if(areas.Length==0)return double.PositiveInfinity;
        if(r.MinimumMeanContinentWidth>0){
            var widths=Widths(m,r.Size,n);
            double target=r.MinimumMeanContinentWidth*(n==N?1:.96);
            if(widths.Length==0 || widths.Average()<target ||
                widths.Count(w=>w>=target)*2<=widths.Length)return double.PositiveInfinity;
        }
        if(r.MinimumContinentGap>0){
            int error=Abs(m.Continents-r.ContinentCount);
            if(error>r.ContinentCountTolerance || m.SpawnArea<3000)return double.PositiveInfinity;
            double gap=Gap(m,r.Size,n,true);
            if(n==N && gap<r.MinimumContinentGap)return double.PositiveInfinity;
            double islands=Abs(m.Islands-r.IslandCount)/(double)Max(15,r.IslandCount);
            double fit=60*Abs(1-land-r.OceanFraction)+.06*error+.55*islands
                +4*Max(0,r.BasinWidth-clear)+8*Max(0,areas[0]-.32*land)
                +80*Max(0,(r.MinimumContinentGap-gap)/(double)r.Size)
                -6*Min(.14,gap/r.Size);
            if(r.AverageOceanGap>0 && n==N)
                fit+=Min(2,Abs(Gap(m,r.Size)-r.AverageOceanGap)/r.AverageOceanGap);
            return fit;
        }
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

    // Place the two possible starts first, then fit shelves into the remaining
    // ocean. Project their radii onto each line of centers for a cheap spacing
    // estimate. Only the final coast survey decides whether a layout passes.
    static void PlaceShelves(Continental c,Request r)
    {
        int salt=0;
        double Roll()=>Preset.RandomAt(c.Variant,++salt,c.Seed);
        int count=r.ContinentCount+(int)(Roll()*(2*r.ContinentCountTolerance+1))-r.ContinentCountTolerance;
        var shelves=c.Shelves=new Continental.Shelf[count];
        var weights=Enumerable.Range(0,count).Select(i=>.58+Roll()).ToArray();
        Array.Sort(weights,2,count-2);
        Array.Reverse(weights,2,count-2);
        double scale=Sqrt((1-r.OceanFraction)/PI/weights.Sum(w=>w*w))*(.95+.14*Roll());
        double gap=r.MinimumContinentGap/(double)r.Size;
        // Vary the width and latitude of a basin along the wrap seam.
        double seaX=Preset.RandomAt(c.Variant,-1,c.Seed)<.5?.16:.84;
        double seaZ=.1+.8*Preset.RandomAt(c.Variant,-2,c.Seed);
        double seaRadius=r.BasinWidth*Preset.RandomAt(c.Variant,-3,c.Seed)*.32;
        for(int i=0;i<count;i++){
            double radius=scale*weights[i],stretch=1+.62*Roll();
            double a=1/Pow(radius*stretch,2),b=1/Pow(radius/stretch,2);
            double angle=PI*Roll(),u=Cos(angle),v=Sin(angle);
            var s=shelves[i]=new Continental.Shelf{XX=u*u*a+v*v*b,XZ=2*u*v*(a-b),ZZ=v*v*a+u*u*b};
            if(i<2){
                double sign=i==0?(Roll()<.5?-1:1):Sign(.5-shelves[0].Z);
                s.X=.5+(Roll()-.5)*1.35*radius;
                s.Z=(i==0?.5:sign<0?.25725:.74275)+sign*radius*(.24+.42*Roll());
                continue;
            }
            double best=double.NegativeInfinity;
            for(int attempt=0;attempt<120;attempt++){
                double x=.08+.84*Roll(),z=.08+.84*Roll();
                double edge=Min(Min(x,1-x),Min(z,1-z));
                double space=Min(gap+.085,2*(edge-radius)+.05);
                double seaDistance=Sqrt((x-seaX)*(x-seaX)+(z-seaZ)*(z-seaZ));
                space=Min(space,seaDistance-seaRadius);
                for(int j=0;j<i;j++){
                    var other=shelves[j];
                    double dx=x-other.X,dz=z-other.Z,d=Sqrt(dx*dx+dz*dz);
                    if(d<.001){space=-1;break;}
                    double sum=1/Sqrt(other.DistanceSquared(x,z))+1/Sqrt(s.DistanceSquared(dx,dz));
                    space=Min(space,d*(1-sum));
                }
                space+=.04*Roll();
                if(space>best){best=space;s.X=x;s.Z=z;}
            }
        }
        c.Frequency=9+7*Roll();
        c.Threshold=0;
    }

    static void SelectContinental(string path,Request r,int seed)
    {
        if(!(r.OceanFraction>=.5 && r.OceanFraction<=.95 && r.BasinWidth>=0 && r.BasinWidth<=.6 && r.Grouping>=0 && r.Grouping<=1))
            throw new ArgumentException("OceanFraction must be 0.5–0.95 and BasinWidth 0–0.6 and Grouping 0–1.");
        var models=new List<Continental>();
        if(r.MinimumMeanContinentWidth<0 || r.MinimumMeanContinentWidth>r.Size)
            throw new ArgumentException("MinimumMeanContinentWidth must be within the map size.");
        if(r.MinimumContinentGap<0 || r.MinimumContinentGap>=r.Size || r.ContinentCountTolerance<0 ||
            (r.MinimumContinentGap>0 && (r.ContinentCountTolerance>r.ContinentCount-2 ||
             r.ContinentCountTolerance>100-r.ContinentCount)))
            throw new ArgumentException("Check MinimumContinentGap and choose a continent range within 2–100.");
        double freq=Clamp(9*Sqrt(r.ContinentCount/25.0),3,15);
        double detail=Clamp(.5+.19*Sqrt(r.IslandCount/60.0),.45,.83);
        // Broader ocean margins leave less room for land. Center the search
        // on a lower threshold and vary it with the requested water coverage.
        double threshold=.19+(r.OceanFraction-.735)*3.7;
        int limit=r.MinimumContinentGap>0?1152:768;
        for(int k=0;k<85000 && models.Count<limit;k++){
            var c=new Continental{Seed=seed,Size=r.Size,Variant=k,Grouping=r.Grouping,WarpedMargins=true,
                Frequency=freq*(.83+.72*Preset.RandomAt(k,19,seed)),
                Threshold=threshold+.28*(Preset.RandomAt(k,71,seed)-.5),
                Detail=detail+.16*(Preset.RandomAt(k,7,seed)-.5)};
            if(r.MinimumContinentGap>0)PlaceShelves(c,r);
            if(Inland(c,.5)>=.14 && Max(Inland(c,.25725),Inland(c,.74275))>=.14)models.Add(c);
        }
        if(models.Count==0)throw new InvalidOperationException("No inland starts found for this seed.");
        const int coarse=250;
        var opts=new ParallelOptions{ MaxDegreeOfParallelism=Min(Environment.ProcessorCount,8) };
        var ranks=new double[models.Count];
        Parallel.For(0,models.Count,opts,i=>ranks[i]=Rate(r,Probe(models[i],coarse,null,r),coarse));
        var ranked=Enumerable.Range(0,models.Count).OrderBy(i=>ranks[i]).Take(108).ToArray();
        var native=Sample(r.Size,seed,5f,(float)Round(1-r.OceanFraction,4));
        // Fine coastal detail can invalidate a coarse crossing. Try the next
        // batch before giving up, without relaxing the requested separation.
        foreach(var top in ranked.Chunk(36)){
            var results=new Result[top.Length];
            Parallel.For(0,top.Length,opts,j=>{
                int i=top[j];
                results[j]=Probe(models[i],N,native,r);
                ranks[i]=Rate(r,results[j],N);
            });
            int pick=Enumerable.Range(0,top.Length).MinBy(j=>ranks[top[j]]);
            if(!double.IsFinite(ranks[top[pick]]))continue;
            var selected=models[top[pick]];
            Write(path,r,seed,results[pick],selected);
            Console.WriteLine($"Continental survey, variant {selected.Variant}. Cylinder World hemisphere {Hemisphere(selected)}.");
            return;
        }
        throw new InvalidOperationException("No layout met the continent count, width and ocean gap. Try a larger map or a different seed.");
    }
}
