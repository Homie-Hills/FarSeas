using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static System.Math;

namespace FarSeas;
static class Survey
{
    static Preset p;
    static int n,step;
    static byte[] grid;
    static int Pos(int x,int z) => (z+p.Size/2)/step*n+(x+p.Size/2)/step;

    static int Main()
    {
        try { Run(); return 0; }
        catch(Exception ex) {
            Console.Error.WriteLine("Far Seas survey failed. "+ex.Message);
            return 1;
        }
    }

    static void Run()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.SetCurrentDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));
        p=JsonSerializer.Deserialize<Preset>(File.ReadAllText("Server/ModConfig/farseas.json"));
        p.Prepare();
        var world=JsonDocument.Parse(File.ReadAllText("Server/World.json")).RootElement;
        var cfg=world.GetProperty("WorldConfig");
        var f=cfg.GetProperty("WorldConfiguration");
        if (cfg.GetProperty("Seed").GetString()!=p.Seed.ToString() ||
            f.GetProperty("worldWidth").GetString()!=p.Size.ToString() || f.GetProperty("worldLength").GetString()!=p.Size.ToString() ||
            world.GetProperty("MapSizeX").GetInt32()!=p.Size || world.GetProperty("MapSizeZ").GetInt32()!=p.Size)
            throw new Exception("Match both sizes and seeds in World.json to farseas.json.");
        n=Min(6144,p.Size/1024);
        while(p.Size%n!=0) n--;
        step=p.Size/n;
        grid=new byte[n*n];
        Parallel.For(0,n,j=>{
            for(int i=0;i<n;i++)
                if(p.Coast((i+.5)*step-p.Size/2,(j+.5)*step-p.Size/2)>0) grid[j*n+i]=1;
        });
        int total=grid.Count(b=>b!=0);
        if(grid.Take(n).Any(b=>b!=0)||grid.TakeLast(n).Any(b=>b!=0)||
          Enumerable.Range(0,n).Any(i=>grid[i*n]!=0||grid[(i+1)*n-1]!=0)) throw new Exception("Land touches the world border.");
        var sites=new List<object>();
        var widths=new List<int>();
        var spans=new List<int>();
        var q=new Queue<int>();
        int mainland=0;
        foreach (var b in p.Active) {
            if(Abs(b.X)>=p.Size/2 || Abs(b.Z)>=p.Size/2) throw new Exception("Outside world: "+b.Name);
            int start=Pos(b.X,b.Z);
            if(grid[start]!=1)throw new Exception("Check for merged or undersampled land: "+b.Name);
            int lo=n,hi=0,top=n,bot=0,count=0,longest=0;
            void Visit(int k) {
                if(grid[k]!=1) return;
                grid[k]=2; q.Enqueue(k);
            }
            Visit(start);
            while(q.TryDequeue(out int k)) {
                int i=k%n,j=k/n;
                count++; lo=Min(lo,i);hi=Max(hi,i);top=Min(top,j);bot=Max(bot,j);
                Visit(k-n); Visit(k+n); Visit(k-1); Visit(k+1);
            }
            for(int j=top;j<=bot;j++) {
                int run=0;
                for(int i=lo;i<=hi;i++) {
                    int k=j*n+i;
                    if(grid[k]!=2){run=0;continue;}
                    longest=Max(longest,++run);
                    grid[k]=3;
                }
            }
            int width=(hi-lo+1)*step, length=(bot-top+1)*step, span=longest*step;
            if(!b.Island) {mainland+=count; widths.Add(width);spans.Add(span);}
            Console.WriteLine($"{b.Name,-12} {width,9} x {length,9}   straight {span,9}");
            sites.Add(new {b.Name,b.X,b.Z,b.Island,width,length,span});
        }
        double ocean=100.0*(1-(double)total/grid.Length), share=100.0*mainland/total;
        Console.WriteLine($"Ocean {ocean:F3}%  mainland share {share:F3}%  mean width {widths.Average():N0}  straight {spans.Average():N0}");
        var routes=new List<object>();
        for(int i=0;i<p.Active.Length;i++){
            var (index,gap)=p.Crossings[i];
            if(index<0) continue;
            routes.Add(new {from=p.Active[i].Name,to=p.Active[index].Name,gap});
        }
        Console.WriteLine($"Continents {widths.Count}, islands {p.Active.Length-widths.Count}, mean nearest ocean gap {p.MeanGap:N0} blocks");
        for(int x=0;x>-1000000;x-=100) if(p.Coast(x,0)<0){Console.WriteLine($"First ocean west at {x}");break;}
        int at=0;
        var basin=p.BasinAt(1792,768);
        for(int z=500;z<1040;z++) if(basin.Depth(1792,z)>0)at=z;
        Console.WriteLine("Stream at x 1792, last wet z "+at);
        var map=Render(grid,n,n,false);
        File.WriteAllBytes("Preview/Overview.png",map);
        var local=new byte[1600*800];
        Parallel.For(0,800,j=>{
            for(int i=0;i<1600;i++) {
                int x=i*2,z=j*2;
                var b=p.BasinAt(x/32*32,z/32*32);
                if(b.Near(x,z) && b.Depth(x,z)>0)local[j*1600+i]=1;
            }
        });
        var inset=Render(local,1600,800,true);
        File.WriteAllBytes("Preview/Basin.png",inset);
        string json=JsonSerializer.Serialize(new {p.Size,p.Seed,p.BasinChance,p.StarterBasin,step,sites,routes,continents=widths.Count,islands=p.Active.Length-widths.Count,p.AverageOceanGap,p.MeanGap,ocean,share,mean=widths.Average(),straight=spans.Average()});
        File.WriteAllText("Preview/Survey.json",json);
        if(File.Exists("Source/Chart.template"))
            File.WriteAllText("Chart.html",File.ReadAllText("Source/Chart.template").Replace("@DATA@",json)
                .Replace("@MAP@",Convert.ToBase64String(map)).Replace("@LOCAL@",Convert.ToBase64String(inset)));
    }

    // Indexed-colour PNG, with a distance tint for legibility. This is a
    // shoreline diagram. The colours do not represent elevation or depth.
    internal static byte[] Render(byte[] a,int w,int h,bool local)
    {
        var d=new byte[a.Length]; Array.Fill(d,(byte)250);
        for(int k=w+1;k<a.Length-w-1;k++) {
            bool land=a[k]!=0;
            if((a[k-1]!=0)!=land || (a[k+1]!=0)!=land || (a[k-w]!=0)!=land || (a[k+w]!=0)!=land)d[k]=0;
            else d[k]=(byte)Min(250,Min(Min(d[k-1],d[k-w])+3,Min(d[k-w+1],d[k-w-1])+4));
        }
        var pixels=new byte[(w+1)*h];
        for(int k=a.Length-1;k>=0;k--) {
            if(k<a.Length-w-1)
                d[k]=(byte)Min(d[k],Min(Min(d[k+1],d[k+w])+3,Min(d[k+w+1],d[k+w-1])+4));
            bool water=local ? a[k]!=0 : a[k]==0;
            int tint=d[k] switch {0=>0,<5=>1,<15=>2,<32=>3,<63=>4,<105=>5,<180=>6,_=>7};
            pixels[k+k/w+1]=(byte)((water?0:8)+tint);
        }
        return Png(w,h,pixels,Convert.FromHexString(local ?
            "267D8B287E8D1F73861B677A175C70155568134E62114C5EFAE6B9F8E4B3E9DBA9D9D6A8C7CDA3B8C8A2B0C4A1ABC09F":
            "68B8B04C9E9D368786246F78205E6C195463154D5D124758F5DEACF9E6B9ECDEB0D9D8A7C9D1A3BCCBA2B4C7A2A8BF9C"));
    }

    // Each scanline starts with filter byte 0. Without a palette, use RGB.
    internal static byte[] Png(int w,int h,byte[] pixels,byte[] palette=null)
    {
        var png=new MemoryStream();
        png.Write(Convert.FromHexString("89504E470D0A1A0A"));
        byte[] Big(int x){byte[] b=new byte[4]; BinaryPrimitives.WriteInt32BigEndian(b,x);return b;}
        void Chunk(string tag,byte[] data){
            png.Write(Big(data.Length));
            uint crc=0xffffffff;
            foreach(var buf in new[]{Encoding.ASCII.GetBytes(tag),data}) {
                png.Write(buf);
                foreach(byte b in buf){crc^=b;for(int i=0;i<8;i++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
            }
            png.Write(Big((int)~crc));
        }
        Chunk("IHDR",Big(w).Concat(Big(h)).Concat(new byte[]{8,(byte)(palette==null?2:3),0,0,0}).ToArray());
        if(palette!=null)Chunk("PLTE",palette);
        var compressed=new MemoryStream();
        using(var stream=new ZLibStream(compressed,CompressionLevel.Fastest,true))stream.Write(pixels);
        Chunk("IDAT",compressed.ToArray());Chunk("IEND",Array.Empty<byte>());
        return png.ToArray();
    }
}
