using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading.Tasks;
using Vintagestory.ServerMods;
using static System.Math;

namespace FarSeas;

// Offline survey. Vanilla mode exports world settings alone. Continental mode
// also exports the parameters used by the server-side ocean adjustment.
static partial class Vanilla
{
    record Request(int? Seed, int Size, int ContinentCount, int IslandCount, int AverageOceanGap,
        string Mode="Vanilla", double OceanFraction=.735, double BasinWidth=.36, double Grouping=.95,
        int MinimumContinentGap=0, int ContinentCountTolerance=0, TerrainSettings Terrain=null,
        int MinimumMeanContinentWidth=0);
    record Land(int Area, int West, int North, int East, int South, List<int> Shore);
    record Result(float Scale, float Cover, byte[] Cells, List<Land> Bodies, int SpawnArea)
    {
        public int Continents => Bodies.Count(b=>b.Area>=3000);
        public int Islands => Bodies.Count-Continents;
    }
    const int N=1000;
    static readonly JsonSerializerOptions Json=new() { WriteIndented=true };

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        AssemblyLoadContext.Default.Resolving+=(context,name)=>{
            foreach(var dir in new[]{"","Mods","Lib"}){
                var path=Path.Combine(args[0],dir,name.Name+".dll");
                if(File.Exists(path))return context.LoadFromAssemblyPath(path);
            }
            return null;
        };
        try {
            var r=JsonSerializer.Deserialize<Request>(File.ReadAllText(args[1]));
            if(r==null || r.Size<102400 || r.Size>67108864 || r.Size%1024!=0 ||
                r.ContinentCount<1 || r.ContinentCount>100 || r.IslandCount<0 ||
                r.IslandCount>100-r.ContinentCount || r.AverageOceanGap<0 ||
                r.AverageOceanGap>=r.Size || (r.AverageOceanGap>0 && r.ContinentCount+r.IslandCount<2))
                throw new ArgumentException("Check the world size, counts (1 to 100 total) and ocean gap.");
            int seed=args.Length>3 && args[3]!="" ? int.Parse(args[3]) : r.Seed??Random.Shared.Next(1,int.MaxValue);
            if(seed<1) throw new ArgumentException("Use a positive integer seed or null.");
            if(r.Mode=="Continental"){
                r.Terrain?.Validate();
                SelectContinental(args[2],r,seed);
            }
            else if(r.Mode=="Vanilla")Write(args[2],r,seed,Choose(r,seed));
            else throw new ArgumentException("Mode must be Continental or Vanilla.");
            return 0;
        } catch(Exception e) { Console.Error.WriteLine(e.Message);return 1; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static byte[] Sample(int size,int seed,float scale,float cover)
    {
        // Sample the game's own unblurred ocean layer. The five-pixel coastal
        // blur, individual structures, tiny forced spawn patch and height pass
        // are below the intended resolution of this overview.
        var grid=new byte[N*N];
        int step=TerraGenConfig.oceanMapScale;
        var coords=Enumerable.Range(0,N).Select(i=>(int)((i+.5)*size/N/step)).ToArray();
        int workers=Min(8,Environment.ProcessorCount);
        Parallel.For(0,workers,k=>{
            var ocean=GenMaps.GetOceanMapGen(seed+1873L,cover,step,scale,
                new List<XZ>{new XZ(-1,-1)},false);
            var source=ocean.GetType().GetField("parent",BindingFlags.Instance|BindingFlags.NonPublic);
            if(source?.GetValue(ocean) is not MapLayerBase raw)
                throw new InvalidOperationException("Unsupported vanilla ocean layer. Expected VS 1.22.8.");
            for(int z=k;z<N;z+=workers)
            for(int x=0;x<N;x++)
                if(raw.GenLayer(coords[x],coords[z],1,1)[0]<128)grid[z*N+x]=1;
        });
        return grid;
    }

    static Result Measure(byte[] grid,float scale,float cover,int n=N)
    {
        var bodies=new List<Land>();
        var pending=new Queue<int>();
        int spawnArea=0;
        for(int i=0;i<grid.Length;i++){
            if(grid[i]!=1)continue;
            int area=0,west=n,north=n,east=0,south=0;
            bool atCenter=false;
            var shores=new List<int>();
            pending.Enqueue(i);grid[i]=2;
            while(pending.TryDequeue(out var k)){
                int x=k%n,z=k/n;
                area++;
                if(x==n/2 && z==n/2) atCenter=true;
                west=Min(west,x);east=Max(east,x);north=Min(north,z);south=Max(south,z);
                bool coast=false;
                void Visit(int j){
                    if(grid[j]==0)coast=true;
                    if(grid[j]!=1)return;
                    grid[j]=2;pending.Enqueue(j);
                }
                if(x>0)Visit(k-1);
                if(x<n-1)Visit(k+1);
                if(z>0)Visit(k-n);
                if(z<n-1)Visit(k+n);
                if(coast)shores.Add(k);
            }
            area*=N/n*(N/n);
            if(atCenter)spawnArea=area;
            // Fixed area thresholds across seeds. All smaller islets remain.
            if(area>=50)bodies.Add(new(area,west,north,east,south,shores));
        }
        return new(scale,cover,grid,bodies,spawnArea);
    }

    // Measure between cell edges. The original mean includes islands. The
    // mainland minimum checks each pair once, including east-west wrapping.
    static double Gap(Result m,int size,int n=N,bool continentsOnly=false)
    {
        var b=continentsOnly?m.Bodies.Where(a=>a.Area>=3000).ToList():m.Bodies;
        if(b.Count<2)return 0;
        int Diff(int lo,int hi,int a,int z)=>Max(0,Max(lo-z,a-hi)-1);
        // Cylinder World 1.1.2 places its jump lines 512 blocks in from
        // each side on the standard map. Round the inset up on coarse grids.
        int circumference=n-(int)Ceiling(1024.0*n/size);
        int EastWest(int lo,int hi,int a,int z){
            int direct=Diff(lo,hi,a,z);
            return continentsOnly?Min(direct,Max(0,circumference-Max(z-lo,hi-a)-1)):direct;
        }
        int Lower(Land a,Land c){
            int x=EastWest(a.West,a.East,c.West,c.East),z=Diff(a.North,a.South,c.North,c.South);
            return x*x+z*z;
        }
        double sum=0;
        int best=int.MaxValue;
        for(int i=0;i<b.Count;i++){
            var a=b[i];
            if(!continentsOnly)best=int.MaxValue;
            var others=continentsOnly?b.Skip(i+1):b.Where(t=>t!=a);
            foreach(var c in others.OrderBy(t=>Lower(a,t))){
                if(Lower(a,c)>=best)break;
                foreach(var p in a.Shore){
                    int x=p%n,z=p/n;
                    int u=EastWest(x,x,c.West,c.East),v=Diff(z,z,c.North,c.South);
                    if(u*u+v*v>=best)continue;
                    foreach(var q in c.Shore){
                        int dx=EastWest(x,x,q%n,q%n),dz=Max(0,Abs(z-q/n)-1);
                        best=Min(best,dx*dx+dz*dz);
                    }
                }
            }
            if(!continentsOnly)sum+=Sqrt(best);
        }
        return (continentsOnly?Sqrt(best):sum/b.Count)*size/n;
    }

    static Result Choose(Request r,int seed)
    {
        // Fit two native world settings. Never edit pixels to meet a quota.
        double center=54.0*r.Size/1024000*Sqrt(85.0/(r.ContinentCount+r.IslandCount));
        double score=double.PositiveInfinity;
        Result best=null;
        foreach(double factor in new[]{1,.92,1.09,.81,1.23,.7,1.44,.58,1.7,.48,2.0})
        foreach(float cover in new[]{.28f,.22f,.34f,.16f,.4f,.1f}){
            float scale=(float)Round(center*factor,3);
            var m=Measure(Sample(r.Size,seed,scale,cover),scale,cover);
            double error=Abs(m.Continents-r.ContinentCount)/(double)r.ContinentCount
                +Abs(m.Islands-r.IslandCount)/(double)Max(1,r.IslandCount);
            if(m.SpawnArea<3000)error+=m.SpawnArea<50?.65:.18;
            if(error>=score)continue;
            if(r.AverageOceanGap>0)
                error+=Abs(Gap(m,r.Size)-r.AverageOceanGap)/r.AverageOceanGap;
            if(error>=score)continue;
            best=m;score=error;
            if(score==0)return best;
        }
        return best;
    }

    static void Write(string path,Request r,int seed,Result m,Continental model=null)
    {
        string size=r.Size.ToString(),landcover=m.Cover.ToString(),oceanscale=m.Scale.ToString();
        int gap=(int)Round(Gap(m,r.Size));
        if(model!=null)model.Terrain=r.Terrain;
        int height=model?.Terrain==null?256:TerrainSettings.WorldHeight;
        var config=new Dictionary<string,object>{{"worldWidth",size},{"worldLength",size},
            {"worldHeight",height},{"landcover",landcover},{"oceanscale",oceanscale}};
        if(model?.Terrain?.RegionalBiomes==true){
            config["polarEquatorDistance"]=(r.Size/2).ToString();
            config["startingClimate"]="hot";
        }
        var world=new {MapSizeX=r.Size,MapSizeZ=r.Size,MapSizeY=height,
            WorldConfig=new {Seed=seed.ToString(),WorldType="standard",WorldConfiguration=config}};
        var clear=OpenSquare(m.Cells,N);
        // Share of all land in the strip within 10% of any map edge.
        int land=0,outerLand=0;
        for(int k=0;k<m.Cells.Length;k++){
            if(m.Cells[k]==0)continue;
            land++;
            int x=k%N,z=k/N;
            if(x<N/10 || x>=N-N/10 || z<N/10 || z>=N-N/10)outerLand++;
        }
        var widths=Widths(m,r.Size,N);
        var summary=new {seed,r.Size,targets=r,landcover,oceanscale,step=r.Size/(double)N,
            continentWidths=widths,meanContinentWidth=(int)Round(widths.DefaultIfEmpty().Average()),
            openSquareBlocks=(int)(clear.width*(double)r.Size/N),openSquareWest=clear.x,openSquareNorth=clear.z,
            largestAreas=m.Bodies.Select(b=>b.Area).OrderDescending().Take(10).ToArray(),
            cylinderSpawn=model==null?null:Hemisphere(model),
            m.Continents,m.Islands,meanGap=gap,oceanPercent=(N*N-land)*100.0/(N*N),
            outerLandPercent=outerLand*100.0/Max(1,land),
            minimumContinentGap=(int)Floor(Gap(m,r.Size,N,true)),
            centerLandSamples=m.SpawnArea,continentMinSamples=3000,islandMinSamples=50};
        Directory.CreateDirectory(path);
        if(model?.Terrain?.RegionalBiomes==true)BiomePreview(path,model,m);
        if(model!=null)File.WriteAllText(Path.Combine(path,"continental.json"),JsonSerializer.Serialize(model,Json));
        File.WriteAllText(Path.Combine(path,"World.json"),JsonSerializer.Serialize(world,Json));
        File.WriteAllText(Path.Combine(path,"Survey.json"),JsonSerializer.Serialize(summary,Json));
        File.WriteAllBytes(Path.Combine(path,"Overview.png"),Survey.Render(m.Cells,N,N,false));
        if(model?.Terrain!=null)TerrainPreview(path,model);
        Console.WriteLine($"Seed {seed}, landcover {landcover}, oceanscale {oceanscale}. Survey estimates {m.Continents} continents, {m.Islands} islands, mean gap {gap} blocks.");
        Console.WriteLine($"Map and settings saved in {path}");
    }
}
