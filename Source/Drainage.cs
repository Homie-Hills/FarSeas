using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static System.Math;

namespace FarSeas;

static partial class Vanilla
{
    // Carry shelter from cell to cell, mixing neighboring air columns.
    // Water restores humidity. The loss of moisture persists after descent
    // and decays with distance instead of sampling discrete offset ridges.
    static byte[] WindSurvey(Continental c,Landscape field,byte[] land)
    {
        var elevation=new double[N*N];
        var shadow=new double[N*N];
        double step=c.Size/(double)N;
        double decay=Exp(-step/(.23*c.Terrain.RangeScale));
        for(int k=0;k<land.Length;k++){
            if(land[k]==0)continue;
            double x=(k%N+.5)*step,z=(k/N+.5)*step;
            elevation[k]=field.Belt(x,z)*Clamp(field.Backbone(x,z)/140,.55,1.12);
        }
        foreach(int sign in new[]{1,-1}){
            var prev=new double[N];
            var next=new double[N];
            for(int i=0;i<N;i++){
                int x=sign>0?i:N-1-i;
                for(int j=1;j<N-1;j++){
                    int k=j*N+x;
                    if(land[k]==0){next[j]=0;continue;}
                    double upstream=.54*prev[j]+.23*(prev[j-1]+prev[j+1]);
                    double ridge=elevation[k];
                    next[j]=Max(upstream*decay,ridge);
                    double w=Clamp((Abs(2*(j+.5)/N-1)-.28)/.11,0,1);
                    w=w*w*(3-2*w);
                    double lift=ridge-upstream;
                    shadow[k]+=(sign==1?w:1-w)*(lift>0?-2.2*lift:-1.23*lift);
                }
                (prev,next)=(next,prev);
            }
        }
        return Array.ConvertAll(shadow,d=>(byte)Clamp(Round(127+127*d),0,254));
    }

    // Priority flood from the sea gives every inland depression a spill
    // path. Reverse the visit order to accumulate each tributary's basin.
    static byte[] Drainage(Continental c,Landscape field)
    {
        const int n=BiomePlan.FlowGrid;
        double step=c.Size/(double)n;
        var level=new float[n*n];
        Parallel.For(0,n,new ParallelOptions{MaxDegreeOfParallelism=8},j=>{
            for(int i=0;i<n;i++){
                double x=(i+.5)*step,z=(j+.5)*step;
                double coast=c.Height(x/c.Size,z/c.Size);
                if(coast<=0)continue;
                double hills=18+12*Continental.Noise(x/17500,z/17500,c.Seed+83);
                // Small variations in bedrock break up parallel fall lines
                // on broad slopes and encourage neighboring streams to join.
                double rock=18*Continental.Noise(x/5800,z/5800,c.Seed+84)
                    +8*Continental.Noise(x/2700,z/2700,c.Seed+85);
                level[j*n+i]=(float)(1+Min(1,coast*3)*(hills+field.Belt(x,z)*(field.Backbone(x,z)+rock)));
            }
        });
        var queue=new PriorityQueue<int,(float,int)>();
        var order=new List<int>();
        var area=new int[n*n];
        var flow=new byte[n*n];
        var offset=new int[8];
        for(int d=0;d<8;d++)offset[d]=Landscape.FlowZ[d]*n+Landscape.FlowX[d];
        for(int k=0;k<level.Length;k++){
            if(level[k]==0)continue;
            for(int d=0;d<8;d++){
                if(level[k+offset[d]]!=0)continue;
                area[k]=1;
                queue.Enqueue(k,(level[k],k));
                break;
            }
        }
        while(queue.TryDequeue(out int k,out var priority)){
            order.Add(k);
            for(int d=0;d<8;d++){
                int j=k+offset[d];
                if(area[j]!=0 || level[j]==0)continue;
                area[j]=1;
                flow[j]=(byte)((d+4)%8+8);
                level[j]=Max(level[j],priority.Item1+.001f);
                queue.Enqueue(j,(level[j],j));
            }
        }
        for(int i=order.Count-1;i>=0;i--){
            int k=order[i];
            if(flow[k]==0)continue;
            int dir=flow[k]&7;
            double slope=0;
            for(int d=0;d<8;d++){
                double grade=(level[k]-level[k+offset[d]])*((d&1)==0?1:.70710678);
                if(grade>slope){dir=d;slope=grade;}
            }
            area[k+offset[dir]]+=area[k];
            int width=(int)Clamp(Round(6*Log2(area[k]/4.0)),0,31);
            flow[k]=width==0?(byte)0:(byte)(width*8+dir);
        }
        return flow;
    }
}
