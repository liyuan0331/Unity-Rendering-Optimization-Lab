using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;
using CityView=CityShadows.View;

public static partial class RegionExperiment
{
    // Match the supplied view with the original 47 degree lens. Retain the
    // uncompressed crop in Library for pixel analysis and offline slow motion.
    public static void MeasureBlend()=>MeasureWall(false);
    static void MeasureWall(bool jump)
    {
        const int x0=56,y0=309,w=192,h=176;
        var city=jump?JumpSetup():BlendSetup();
        var cam=city.Game.Eye;
        var rt=NativeTarget(cam,839,646,1);
        var field=city.Field;
        var truth=TeacherTarget(field);
        if(!truth.Create())throw new InvalidOperationException();
        var crop=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var prev=new byte[3,w*h];
        var csv=new StringBuilder("frame,method,point_red,points,peak_step,step10,network_updates\n");
        using var raw=File.Create(jump?"Library/JumpMotion.rgb":"Library/WallMotion.rgb");
        var names=jump?new[]{"11.1","11.2","reference"}:new[]{"11.0","11.1","reference"};
        void Render(int frame,int mode,int count)
        {
            cam.Render();
            var was=RenderTexture.active;
            RenderTexture.active=rt;
            crop.ReadPixels(new Rect(x0,0,w,h),0,0,false);
            RenderTexture.active=was;
            var bytes=crop.GetRawTextureData();
            if(frame>=0)raw.Write(bytes,0,bytes.Length);
            int point=bytes[3*((h-1-430+y0)*w+128-x0)];
            int peak=0,pops=0,n=0;
            // Rectangular subset of the red wall excluding the annotation,
            // foreground roof and every silhouette, in screenshot coordinates.
            for(int y=347;y<=450;y++)
            for(int x=89;x<=143;x++)
            {
                int i=(h-1-y+y0)*w+x-x0;
                byte r=bytes[i*3];
                int delta=Math.Abs(r-prev[mode,i]);
                if(delta>=10)pops++;
                peak=Math.Max(peak,delta);
                prev[mode,i]=r;n++;
            }
            if(frame>=0)csv.AppendLine($"{frame},{names[mode]},{point},{n},{peak},{pops},{count}");
        }
        try
        {
            for(int i=-1;i<360;i++)
            {
                city.Pose(CityShadows.Shot,(360+i)%360/360f);
                void Draw(CityView mode,int index)
                {
                    city.Display(mode);
                    int start=city.Smooth?.Samples??0;
                    city.Paint();
                    Render(i,index,(city.Smooth?.Samples??0)-start);
                }
                Draw(jump?CityView.Neural:CityView.Legacy,0);
                Draw(jump?CityView.Visibility:CityView.Neural,1);
                CityTruth(city,truth);city.BindTexture(truth,TeacherLayout(field));Render(i,2,0);
            }
            File.WriteAllText($"{(jump?JumpFolder:BlendFolder)}/wall.csv",csv.ToString());
            if(jump)return;
            var copy=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false,true);
            city.Display(CityView.Neural);
            foreach(int index in new[]{1,2,3,0,1})
            {
                city.Select(index);city.Pose(CityShadows.Detail,97/360f);city.Paint();
                int count=city.Smooth.Samples,updates=city.Smooth.Updates;
                city.Paint();
                if(count!=city.Smooth.Samples || updates!=city.Smooth.Updates)throw new Exception("Stale cache");
                cam.Render();ReadEdge(rt,copy);
                string file=$"Library/Detail{index}.png";
                byte[] png=copy.EncodeToPNG();
                if(index==1 && File.Exists(file) && !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(file),png))
                    throw new Exception("Inconsistent layout return");
                File.WriteAllBytes(file,png);
            }
            Object.DestroyImmediate(copy);
            Debug.Log("Continuous shadows 360 frames complete.");
        }
        finally
        {
            cam.targetTexture=null;city.Release();Object.DestroyImmediate(rt);
            Object.DestroyImmediate(truth);Object.DestroyImmediate(crop);
        }
    }
}
