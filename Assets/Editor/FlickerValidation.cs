using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One deterministic sequence per path. Motion and lighting are the
    // same across methods. A lamp cut is scored separately from reversals.
    // Known signals go through the actual probe shader. No readback is
    // needed outside validation. A normal edge crossing must cancel out.
    static void CheckProbeSignal()
    {
        const int n=6;
        var mat=new Material(UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/FlickerProbe.shader"));
        var a=new Texture2D(n,1,TextureFormat.RGBA32,false,true);
        var b=new Texture2D(n,1,TextureFormat.RGBA32,false,true);
        var u=new Texture2D(n,1,TextureFormat.RGBA32,false,true);
        var v=new Texture2D(n,1,TextureFormat.RGBA32,false,true);
        var prev=new RenderTexture(n,1,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var next=new RenderTexture(prev.descriptor);
        var dst=CanvasStudy.Target(n,1,1,0);
        var hold=RenderTexture.active;
        var c=new Color32(80,80,80,255);
        var e=new Color32(100,80,80,255);
        var f=new Color32(120,80,80,255);
        void Row(Texture2D target,params Color32[] pixels)
        {
            target.SetPixels32(pixels);target.Apply(false,false);
        }
        try
        {
            if(!prev.Create() || !next.Create())throw new Exception("Probe calibration failed");
            // Constant, true change, pulse, drift, different channels, below threshold.
            Row(a,c,c,c,c,c,c);
            Row(b,c,e,e,e,e,new Color32(87,80,80,255));
            Row(u,c,e,c,c,c,c);
            Row(v,c,c,c,f,new Color32(100,60,80,255),c);
            mat.SetInt("_History",2);mat.SetInt("_Wall",0);mat.SetInt("_Cut",0);
            mat.SetTexture("_Reference",u);mat.SetTexture("_Previous",a);mat.SetTexture("_OldReference",a);
            Graphics.Blit(b,prev,mat,0);
            mat.SetTexture("_Reference",a);mat.SetTexture("_Previous",b);mat.SetTexture("_OldReference",u);
            Graphics.Blit(v,next,mat,0);
            mat.SetTexture("_Delta",next);mat.SetTexture("_Earlier",prev);
            Graphics.Blit(v,dst,mat,1);ReadEdge(dst,a);
            Color32[] pixels=a.GetPixels32();
            byte[] expected={0,0,20,0,0,7};
            for(int i=0;i<n;i++)if(pixels[i].g!=expected[i])throw new Exception($"Reversal mismatch {i} {pixels[i]}");
            if(pixels[1].r!=0 || pixels[1].b!=20)throw new Exception("True motion did not cancel.");
            mat.SetInt("_Cut",1);Graphics.Blit(v,dst,mat,1);ReadEdge(dst,a);
            if(a.GetPixels32()[2].g!=0 || a.GetPixels32()[2].r!=20)throw new Exception("Cut response incorrect");
            Debug.Log("Lab121 calibrated six known signals and a cut");
        }
        finally
        {
            RenderTexture.active=hold;
            foreach(var o in new Object[]{mat,a,b,u,v,prev,next,dst})Object.DestroyImmediate(o);
        }
    }
    public static void CheckProbe()=>ProbeSequence(false);
    public static void CrossCheckProbe()=>ProbeSequence(true);
    static void ProbeSequence(bool alternate)
    {
        const int w=FlickerStudy.W,h=FlickerStudy.H;
        var active=RenderTexture.active;
        CheckProbeSignal();
        var t=ProbeSetup(alternate?64:128,alternate?4:8);
        var img=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var rgb=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var dst=CanvasStudy.Target(w,h,1,0);
        var data=new Color32[w*h];
        var csv=new StringBuilder("shot,path,frame,event,pixels,reference8,residual8,reverse8,reverse16,peak_reverse,peak_residual,mean_residual,stale_pixels\n");
        byte[] Capture(RenderTexture rt)
        {
            ReadEdge(rt,rgb);return rgb.GetRawTextureData();
        }
        void Snapshot(string file,int mode)
        {
            t.Show(dst,mode,Vector4.zero);ReadEdge(dst,rgb);
            File.WriteAllBytes($"{ProbeFolder}/{file}.png",rgb.EncodeToPNG());
        }
        try
        {
            for(int s=0;s<4;s++)
            for(int m=0;m<3;m++)
            {
                string subject=FlickerStudy.Shots[s],path=(s<2?FlickerStudy.Edges:FlickerStudy.Shadows)[m];
                t.Select(s,m);
                byte[] onCut=null,shown=null;
                var recurrence=new int[w*h];
                byte[] background=null;
                for(int f=0;f<FlickerStudy.Period;f++)
                {
                    t.Advance();
                    if(t.Index!=f || t.Cut!=(s==3 && f>0 && f%30==0))throw new Exception("Sequence mismatch");
                    ReadEdge(t.Marks,img);img.GetRawTextureData<Color32>().CopyTo(data);
                    int valid=0,steps=0,ref8=0,flip=0,large=0,peak=0,worst=0,stale=-1;
                    long total=0;
                    for(int i=0;i<data.Length;i++)
                    {
                        Color32 z=data[i];
                        if(z.a==0)continue;
                        valid++;total+=z.r;
                        if(z.b>=8)ref8++;
                        if(z.r>=8)steps++;
                        if(z.g>=8){flip++;recurrence[i]++;}
                        if(z.g>=16)large++;
                        peak=Math.Max(peak,z.g);worst=Math.Max(worst,z.r);
                    }
                    if(valid==0 || s<2 && valid!=w*h || f<2 && flip!=0 || s==3 && flip!=0)
                        throw new Exception($"Invalid map {subject} {path} {f} {valid} {flip}");
                    if(t.Cut)
                    {
                        // Compare against a fresh frame at the new pose.
                        var visible=Capture(t.Source);
                        onCut=Capture(t.Latest);
                        stale=0;
                        for(int i=0;i<data.Length;i++)
                        {
                            int k=3*i;
                            if(data[i].a!=0 && (visible[k]!=onCut[k] || visible[k+1]!=onCut[k+1] ||
                                visible[k+2]!=onCut[k+2]))stale++;
                        }
                        if(m==2?stale==0:stale!=0)throw new Exception("Delay control failed");
                        shown=visible;
                    }
                    else if(s==3)
                    {
                        if(f>0 && (steps>0 || ref8>0) && !(m==2 && f%30==1))
                            throw new Exception($"Unexpected static change {path} {f}");
                        if(f>1 && f%30==1 && onCut!=null)
                        {
                            var held=Capture(t.Source);
                            if(!System.Linq.Enumerable.SequenceEqual(held,onCut))
                                throw new Exception("Light did not settle on next frame");
                            if(m!=2 && !System.Linq.Enumerable.SequenceEqual(held,shown))
                                throw new Exception("Displayed jump frame differs from hold");
                        }
                    }
                    string ev=f==0?"start":t.Cut?"cut":s==3 && f%30==1 && f>1?"after":s==3?"hold":"move";
                    csv.AppendLine(FormattableString.Invariant($"{subject},{path},{f},{ev},{valid},{ref8},{steps},{flip},{large},{peak},{worst},{total/(double)valid:F6},{stale}"));
                    if(!alternate && s<2 && f==48)background=Capture(t.Source);
                    if(!alternate && f==(s==3?30:48))
                    {
                        if(m==1)
                        {
                            Snapshot(subject,0);Snapshot(subject+"_Reference",1);Snapshot(subject+"_Map",2);
                        }
                        if(m==(s==3?2:0))Snapshot(subject+"_Control",2);
                    }
                }
                if(background!=null)
                {
                    // Fixed screen positions, not tracked surface IDs.
                    // Mark repeated crossings, with the same scale for all paths.
                    for(int i=0;i<recurrence.Length;i++)
                    {
                        float u=Mathf.Clamp01(recurrence[i]/12f);
                        int j=i*3;
                        var c=new Color32((byte)(background[j]*.5f),(byte)(background[j+1]*.5f),(byte)(background[j+2]*.5f),255);
                        var hot=Color32.Lerp(new Color32(255,176,38,255),new Color32(255,42,99,255),u);
                        data[i]=Color32.Lerp(c,hot,Mathf.Sqrt(u));
                    }
                    img.SetPixels32(data);img.Apply(false,false);
                    File.WriteAllBytes($"{ProbeFolder}/{subject}_{path}_Heat.png",img.EncodeToPNG());
                }
                Debug.Log($"Lab121 verified {subject} {path}");
            }
            File.WriteAllText(ProbeFolder+(alternate?"/cross.csv":"/frames.csv"),csv.ToString());
        }
        finally
        {
            RenderTexture.active=active;t.Release();
            Object.DestroyImmediate(img);Object.DestroyImmediate(rgb);Object.DestroyImmediate(dst);
        }
    }
}
