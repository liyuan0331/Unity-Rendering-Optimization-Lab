using System;
using UnityEngine;
using Yuan.Valley141;
using static UnityEngine.Mathf;

namespace Yuan.Ridge143
{
internal sealed partial class RidgeField
{
    const byte Overlap=160, Skyline=255;
    const int Columns=320, Rows=128, EyeRow=32;
    const float Lens=Columns*3.35f;
    byte[] route;
    internal int SkyCount {get; private set;}
    internal int OverlapCount {get; private set;}
    internal float PlanMs {get; private set;}

    // One byte per card survives this analysis. The camera can scrub or reverse
    // anywhere along the route without changing a single selection.
    void BuildRoute()
    {
        double start=Time.realtimeSinceStartupAsDouble;
        route=new byte[Count];
        for(int step=-6;step<=6;step++){
            Score(Centre+step*6,1280,Lens*4);
            for(int i=0;i<Count;i++)
                if(cards[i].spread>.001f&&score[i]<=1)route[i]=Skyline;
        }

        var ink=new Color[Count];
        for(int i=0;i<Count;i++){
            // Representative colour of the canopy, including its fog depth.
            var c=cards[i];
            var leaf=Repeat(c.tone*13,1)<.28f?new Color(.825f,.467f,.151f):new Color(.218f,.409f,.248f);
            var color=Color.Lerp(c.color,leaf,.8f*c.spread)*(.81f+.35f*c.tone);
            ink[i]=Color.Lerp(color,new Color(.82f,.786f,.699f),.63f*Clamp01((c.z-675)/130));
        }
        var baseline=new ushort[Columns*Rows];
        var detailed=new ushort[Columns*Rows];
        var impact=new float[Count];
        for(int step=-6;step<=6;step++){
            Array.Clear(baseline,0,baseline.Length);
            Array.Clear(detailed,0,detailed.Length);
            Array.Clear(impact,0,impact.Length);
            Owners(Centre+step*6,baseline,detailed);
            for(int p=0;p<baseline.Length;p++){
                int a=baseline[p]-1,b=detailed[p]-1;
                if(a==b||a<0||b<0)continue; // count only tree against tree
                int front=cards[a].z<cards[b].z?a:b;
                if(route[front]!=0)continue;
                Color d=ink[a]-ink[b];
                float luma=Abs(.2126f*d.r+.7152f*d.g+.0722f*d.b);
                float contrast=Max(Abs(d.r),Max(Abs(d.g),Abs(d.b)));
                // One sample covers about 16 pixels at 720p. Small differences
                // need more visible area than bright or strongly coloured ones.
                impact[front]+=1+6*luma+3*contrast;
            }
            for(int i=0;i<Count;i++)
                if(impact[i]>=18)route[i]=Overlap;
        }
        foreach(byte mark in route){
            if(mark==Skyline)SkyCount++;
            if(mark==Overlap)OverlapCount++;
        }
        PlanMs=(float)((Time.realtimeSinceStartupAsDouble-start)*1000);
    }

    // Two cheap visibility estimates. Each cell stores the nearest visible card
    // in the fixed skyline baseline and when fitting all available profiles.
    // Draw back to front and insert terrain slices at 8 m intervals.
    void Owners(float cam,ushort[] baseline,ushort[] detailed)
    {
        int next=0;
        for(int z=800;z>=680;z-=8){
            while(next<order.Length&&cards[order[next]].z>=z){
                int i=order[next++];
                var c=cards[i];
                float scale=Lens/c.z,left=(c.x-c.w-cam)*scale+Columns*.5f-.5f;
                float size=c.w*2*scale;
                int x0=Max(0,CeilToInt(left)),x1=Min(Columns-1,FloorToInt(left+size));
                int y0=Max(0,EyeRow+RoundToInt((c.y-Eye)*scale));
                for(int x=x0;x<=x1;x++){
                    int k=i*Samples+Min(Samples-1,(int)((x-left)*Samples/size));
                    int hi=Min(Rows,EyeRow+RoundToInt(fitted[k]*Lens));
                    int lo=route[i]==Skyline?hi:Min(Rows,EyeRow+RoundToInt(proxy[k]*Lens));
                    int offset=x*Rows;
                    for(int y=y0;y<lo;y++)baseline[offset+y]=(ushort)(i+1);
                    for(int y=y0;y<hi;y++)detailed[offset+y]=(ushort)(i+1);
                }
            }
            for(int x=0;x<Columns;x++){
                float wx=cam+(x+.5f-Columns*.5f)*z/Lens;
                int ground=Min(Rows,EyeRow+RoundToInt((Scenery.Hill(wx,z)-Eye)*Lens/z));
                for(int y=0;y<ground;y++)baseline[x*Rows+y]=detailed[x*Rows+y]=0;
            }
        }
    }
}
}
