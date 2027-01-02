using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static System.Math;

namespace FarSeas;

static partial class Vanilla
{
    // Places with similar moisture are easier to join. Crossing a range
    // costs more than following a valley. Ocean cells are impassable.
    static double[] Routes(int source,List<int> land,int[] index,double[] water,double[] ridge)
    {
        var d=Enumerable.Repeat(double.PositiveInfinity,land.Count).ToArray();
        var queue=new PriorityQueue<int,double>();
        d[source]=0;
        queue.Enqueue(source,0);
        while(queue.TryDequeue(out int i,out double total)){
            if(total>d[i])continue;
            int k=land[i];
            for(int dz=-1;dz<=1;dz++)
            for(int dx=-1;dx<=1;dx++){
                if(dx==0 && dz==0)continue;
                int j=index[k+dz*N+dx]-1;
                if(j<0)continue;
                double cost=1+1.8*Abs(water[j]-water[i])+.9*(ridge[i]+ridge[j]);
                double next=total+cost*(dx*dz==0?1:1.41421356);
                if(next>=d[j])continue;
                d[j]=next;
                queue.Enqueue(j,next);
            }
        }
        return d;
    }

    static string[] Grow(Continental c,Landscape field,List<int> land,int[] index,byte[] cells)
    {
        int count=land.Count;
        double radius=Sqrt(count/PI);
        int X(int i)=>land[i]%N;
        int Z(int i)=>land[i]/N;
        double Latitude(int i)=>Abs(2*(Z(i)+.5)/N-1);
        double Dist(int i,int j)=>Sqrt(Pow(X(i)-X(j),2)+Pow(Z(i)-Z(j),2))/radius;
        var water=new double[count];
        var ridge=new double[count];
        for(int i=0;i<count;i++){
            index[land[i]]=i+1;
            (water[i],ridge[i])=field.Climate((X(i)+.5)*c.Size/N,(Z(i)+.5)*c.Size/N);
        }
        // Find a sheltered interior, an exposed coast, then a separate
        // drainage area. The third can be on either side of the first two.
        var all=Enumerable.Range(0,count);
        int dry=all.MaxBy(i=>-water[i]-.25*ridge[i]);
        int wet=all.MaxBy(i=>water[i]+.55*Min(1.4,Dist(i,dry)));
        double Cross(int i)=>Abs((X(i)-X(dry))*(Z(wet)-Z(dry))-(Z(i)-Z(dry))*(X(wet)-X(dry)))/
            (radius*radius*Max(.1,Dist(wet,dry)));
        int third=all.MaxBy(i=>Min(1.5,Min(Dist(i,wet),Dist(i,dry)))+.65*Cross(i)-.4*Abs(water[i]));
        int[] roots={dry,wet,third};
        var scores=roots.Select(i=>Routes(i,land,index,water,ridge)).ToArray();
        for(int i=0;i<count;i++){
            index[land[i]]=0;
            for(int a=0;a<3;a++){
                double moisture=a==0?-1:a==1?1:0;
                scores[a][i]=scores[a][i]/radius+1.9*Abs(Latitude(i)-Latitude(roots[a]))
                    +.85*Pow(water[i]-.55*moisture,2);
            }
        }
        // Adjust only the cost of reaching each source. Keep natural shapes
        // and unequal areas wherever no region crowds out its neighbors.
        double[] bias=new double[3];
        var owner=new int[count];
        var sizes=new int[3];
        for(int pass=0;pass<32;pass++){
            Array.Clear(sizes);
            for(int i=0;i<count;i++){
                int best=0;
                for(int a=1;a<3;a++)
                    if(scores[a][i]+bias[a]<scores[best][i]+bias[best])best=a;
                owner[i]=best;
                sizes[best]++;
            }
            if(sizes.Min()>=.30*count)break;
            for(int a=0;a<3;a++)bias[a]+=1.15*(sizes[a]/(double)count-1.0/3);
       }
        var codes=new string[3];
        for(int a=0;a<3;a++){
            var part=all.Where(i=>owner[i]==a).ToArray();
            double lat=part.Length>0?part.Average(Latitude):Latitude(roots[a]);
            string[] choices=lat switch {
                <.19=>["savanna","dryforest","rainforest"],
                <.37=>["desert","dunes","thornscrub","savanna","dryforest","pineoak","rainforest"],
                <.48=>["steppe","mediterranean","prairie","broadleaf","conifer"],
                <.63=>["colddesert","steppe","prairie","broadleaf","conifer","wetforest"],
                <.73=>["steppe","prairie","conifer","taiga","wetforest"],
                <.80=>["colddesert","taiga","tundra"],
                <.86=>["tundra","colddesert","taiga"],
                _=>["colddesert","tundra","icecap"]
            };
            var available=choices.Where(code=>!codes.Contains(code)).ToArray();
            int pos=a==0?0:a==1?available.Length-1:available.Length/2;
            if(available.Length>=4 && Preset.RandomAt(land[0],a,c.Seed)<.48)pos=pos==0?1:pos-1;
            codes[a]=available[pos];
            byte id=(byte)BiomeCatalog.All.ToList().IndexOf(BiomeCatalog.Get(codes[a]));
            foreach(int i in part)cells[land[i]]=id;
        }
        return codes;
    }

    static void BiomePreview(string path,Continental c,Result m)
    {
        var field=new Landscape(c);
        c.Biomes=new BiomePlan{Shelter=WindSurvey(c,field,m.Cells),Flow=Drainage(c,field)};
        var mainland=m.Bodies.Where(b=>b.Area>=3000).OrderByDescending(b=>b.Area).ToArray();
        const int n=BiomePlan.Grid;
        var owners=Enumerable.Repeat(byte.MaxValue,n*n).ToArray();
        var index=new int[n*n];
        var zones=new string[mainland.Length][];
        var labels=new byte[N*N];
        var todo=new Queue<int>();
        for(int i=0;i<mainland.Length;i++){
            var b=mainland[i];
            var land=new List<int>(b.Area);
            void Visit(int k){
                if(m.Cells[k]==0 || labels[k]!=0)return;
                labels[k]=(byte)(i+1);
                todo.Enqueue(k);
            }
            Visit(b.Shore[0]);
            while(todo.TryDequeue(out int k)){
                land.Add(k);
                if(k%N!=0)Visit(k-1);
                if(k%N!=N-1)Visit(k+1);
                if(k>=N)Visit(k-N);
                if(k<N*N-N)Visit(k+N);
            }
            zones[i]=Grow(c,field,land,index,owners);
        }
        // Extend ownership offshore to cover finer unsurveyed coastal detail.
        for(int i=0;i<owners.Length;i++)if(owners[i]!=byte.MaxValue)todo.Enqueue(i);
        if(todo.Count==0)throw new InvalidOperationException("Regional biomes require at least one mainland.");
        while(todo.TryDequeue(out int k)){
            void Extend(int j){
                if(owners[j]!=byte.MaxValue)return;
                owners[j]=owners[k];
                todo.Enqueue(j);
            }
            if(k%n!=0)Extend(k-1);
            if(k%n!=n-1)Extend(k+1);
            if(k>=n)Extend(k-n);
            if(k<n*n-n)Extend(k+n);
        }
        using var buffer=new MemoryStream();
        using(var zip=new System.IO.Compression.ZLibStream(buffer,System.IO.Compression.CompressionLevel.Fastest,true)){
            zip.Write(owners);
            zip.Write(c.Biomes.Shelter);
            zip.Write(c.Biomes.Flow);
        }
        c.Biomes.Packed=buffer.ToArray();
        c.Biomes.Codes=BiomeCatalog.All.Select(b=>b.Code).ToArray();
        c.Biomes.Validate();
        var rgb=new byte[N*(3*N+1)];
        var names=new string[N*N];
        var exposure=new byte[N*N];
        Parallel.For(0,N,new ParallelOptions{MaxDegreeOfParallelism=8},j=>{
            for(int i=0;i<N;i++){
                int k=j*N+i;
                int color=0x123b55;
                if(m.Cells[k]!=0){
                    var s=field.Habitat((i+.5)*c.Size/N,(j+.5)*c.Size/N);
                    names[k]=s.Type.Code;
                    if(s.Height<65 && Abs(2*(j+.5)/N-1)<.73)exposure[k]=(byte)(s.Shadow>.70?2:1);
                    color=MapColor(s.Type);
                }
                for(int b=0;b<3;b++)rgb[3*k+j+1+b]=(byte)(color>>(16-8*b));
            }
        });
        File.WriteAllBytes(Path.Combine(path,"Biomes.png"),Survey.Png(N,N,rgb));
        var totals=names.Where(s=>s!=null).GroupBy(s=>s).ToDictionary(g=>g.Key,g=>g.Count());
        var continents=Enumerable.Range(0,zones.Length).Select(i=>{
            var counts=Enumerable.Range(0,labels.Length).Where(k=>labels[k]==i+1)
                .GroupBy(k=>names[k]).OrderByDescending(g=>g.Count());
            return new {rank=i+1,mainland[i].Area,primary=zones[i],
                percent=counts.ToDictionary(g=>g.Key,g=>Round(100.0*g.Count()/mainland[i].Area,2))};
        }).ToArray();
        double DesertPercent(int e){
            int count=0,dry=0;
            for(int i=0;i<exposure.Length;i++)if(exposure[i]==e){
                count++;
                if(names[i] is "desert" or "colddesert" or "dunes" or "saltpan")dry++;
            }
            return Round(100.0*dry/Max(1,count),2);
        }
        var catalog=BiomeCatalog.All.Select(b=>new {b.Code,b.Name,color=$"#{MapColor(b):x6}",
            reference=$"#{b.Color:x6}",b.ReliefMeters,samples=totals.GetValueOrDefault(b.Code)});
        var report=new {c.Seed,catalog,continents,leeDesertPercent=DesertPercent(2),otherDesertPercent=DesertPercent(1)};
        File.WriteAllText(Path.Combine(path,"Biomes.json"),JsonSerializer.Serialize(report,Json));
    }

    // Raise dark Blue Marble midtones for readability against the ocean.
    static int MapColor(Biome b)
    {
        int color=0;
        for(int shift=0;shift<=16;shift+=8)
            color|=(int)Round(255*Pow(((b.Color>>shift)&255)/255.0,.58))<<shift;
        return color;
    }
}
