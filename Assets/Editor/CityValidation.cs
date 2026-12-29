using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;
using CityView=CityShadows.View;

public static partial class RegionExperiment
{
    // At a fixed camera, compare pairs separated by 1/60 s of light motion.
    // Subtract the teacher's own change so that a moving shadow is not, by
    // itself, scored as flicker. The teacher uses a larger receiver atlas.
    public static void CheckCity()
    {
        CityViews();
        CompareCity(false);
    }
    public static void CheckBlend()
    {
        MeasureBlend();
        CompareCity(true);
    }
    public static void CheckJump()
    {
        CheckInstant();
        CompareCity(true,true);
    }
    static void CompareCity(bool continuous,bool jump=false)
    {
        var city=jump?JumpSetup():continuous?BlendSetup():CitySetup();
        var views=jump?new[]{CityView.Neural,CityView.Coarse,CityView.Visibility}:
            new[]{CityView.Neural,continuous?CityView.Legacy:CityView.Coarse};
        var cam=city.Game.Eye;
        var src=NativeTarget(cam,1280,720,1);
        var copy=new Texture2D(1280,720,TextureFormat.RGBA32,false,true);
        int n=src.width*src.height;
        var refFrame=new Color32[n];
        var frame=new Color32[n];
        var errors=Array.ConvertAll(views,v=>new short[n*3]);
        var csv=new StringBuilder("layout,pair,frame,method,pixels,abs_rgb,sq_rgb,peak,delta_sq_rgb,delta16\n");
        void Read(Color32[] a)
        {
            cam.Render();ReadEdge(src,copy);
            copy.GetRawTextureData<Color32>().CopyTo(a);
        }
        try
        {
            for(int scene=1;scene<=3;scene++)
            {
                city.Select(scene);
                var field=city.Field;
                var truth=TeacherTarget(field);
                try
                {
                    if(!truth.Create()) throw new InvalidOperationException();
                    for(int i=0;i<16;i++)
                    for(int t=0;t<2;t++)
                    {
                        var eye=i%3==0 ? CityShadows.Shot:StressStudy.Path(i/16f);
                        city.Pose(eye,(i+.2f)/16+t/360f);
                        city.Display(jump?CityView.Visibility:CityView.Neural);city.Paint();
                        CityTruth(city,truth);city.BindTexture(truth,TeacherLayout(field));Read(refFrame);
                        city.BindTexture(field.light);
                        for(int k=0;k<views.Length;k++)
                        {
                            var view=views[k];
                            city.Display(view);
                            if(continuous) city.Paint();
                            Read(frame);
                            var prev=errors[k];
                            long sq=0,abs=0,change=0;
                            int peak=0,pops=0;
                            for(int p=0;p<n;p++)
                            {
                                int r=frame[p].r-refFrame[p].r, g=frame[p].g-refFrame[p].g, b=frame[p].b-refFrame[p].b;
                                sq+=r*r+g*g+b*b;
                                int ar=Math.Abs(r),ag=Math.Abs(g),ab=Math.Abs(b);
                                abs+=ar+ag+ab;
                                peak=Math.Max(peak,Math.Max(ar,Math.Max(ag,ab)));
                                int j=3*p;
                                if(t==0)
                                {
                                    prev[j]=(short)r;prev[j+1]=(short)g;prev[j+2]=(short)b;
                                }
                                else
                                {
                                    r-=prev[j];g-=prev[j+1];b-=prev[j+2];
                                    change+=r*r+g*g+b*b;
                                    if(Math.Abs(r)>=16 || Math.Abs(g)>=16 || Math.Abs(b)>=16) pops++;
                                }
                            }
                            string method=jump?(k==2?"11.2":k==1?"11.1raw":"11.1"):continuous?(k==0?"11.1":"11.0"):view.ToString();
                            csv.AppendLine($"{scene},{i},{t},{method},{n},{abs},{sq},{peak},{change},{pops}");
                            if(sq>n*3L*12*12) throw new InvalidDataException("Check receiver UVs against reference.");
                        }
                    }
                    Debug.Log($"Lab11 validated layout {scene}, projections {field.Draws}.");
                }
                finally{city.BindTexture(field.light);Object.DestroyImmediate(truth);}
            }
            File.WriteAllText($"{(jump?JumpFolder:continuous?BlendFolder:CityOutput)}/quality.csv",csv.ToString());
            Debug.Log("Lab11 validation complete.");
        }
        finally
        {
            cam.targetTexture=null;city.Release();Object.DestroyImmediate(src);Object.DestroyImmediate(copy);
        }
    }
}
