using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string WalkOutput="Results/09";

    // Capture uses the actual scene camera only in this offline batch copy.
    public static void CheckWalk()
    {
        OpenLiveTest();
        Directory.CreateDirectory(WalkOutput);
        var study=LiveLighting.Find();
        var ball=study.surfaces[6].transform;
        var camera=study.GetComponent<Camera>();
        var position=camera.transform.position;
        var rotation=camera.transform.rotation;
        var fov=camera.fieldOfView;
        var center=ball.position;
        var lamp=study.lamp.position;
        var csv=new StringBuilder("route_24ths,eye_x,eye_y,eye_z,fov,pixels,full_raw_pct,direct_raw_pct,indirect_corrected_pct,indirect_noise_pct,block_full_raw_pct,sphere_full_raw_pct\n");
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBAHalf,false,true);
        try
        {
            LiveLighting.Pose(0,out var l,out var s);
            ball.position=new Vector3(s.x,center.y,s.y);
            study.lamp.position=new Vector3(l.x,lamp.y,l.y);
            using (var live=new LiveLighting(study,LiveLighting.FieldSize,linear:true,walk:true))
            foreach(int k in new[]{0,6,9,11,14,16,19,21})
            {
                var eye=WalkCamera.Tour(k/24f);
                camera.transform.SetPositionAndRotation(eye.position,eye.rotation);
                camera.fieldOfView=eye.fov;
                Capture(out int side,out var mean,out var noise);
                if (side!=Resolution) throw new InvalidDataException("Resolution mismatch.");
                live.RenderWalk(eye,0,LiveLighting.Pass.Linear);
                ReadFrame(live,copy);
                var full=copy.GetPixels();
                live.RenderWalk(eye,0,LiveLighting.Pass.Indirect);
                ReadFrame(live,copy);
                var bounce=copy.GetPixels();
                int count=0;
                double error=0,power=0,de=0,dp=0,ie=0,ip=0,nv=0,be=0,bp=0,se=0,sp=0;
                for (int i=0;i<mean.Length;i++)
                {
                    int f=0;
                    while (f<8 && mean[i].Coverage(f)!=64) f++;
                    if (f==8) continue;
                    count++;
                    var pred=new Vector3(full[i].r,full[i].g,full[i].b);
                    var ind=new Vector3(bounce[i].r,bounce[i].g,bounce[i].b);
                    var total=mean[i].direct+mean[i].indirect;
                    float loss=(pred-total).sqrMagnitude;
                    // 05/06's two block coverage bins together cover all its faces.
                    if (f==5 || f==6) {be+=loss; bp+=total.sqrMagnitude;}
                    if (f==7) {se+=loss; sp+=total.sqrMagnitude;}
                    error+=loss;
                    power+=total.sqrMagnitude;
                    de+=(pred-ind-mean[i].direct).sqrMagnitude;
                    dp+=mean[i].direct.sqrMagnitude;
                    ie+=(ind-mean[i].indirect).sqrMagnitude;
                    ip+=mean[i].indirect.sqrMagnitude;
                    nv+=noise[i].sqrMagnitude;
                }
                double Percent(double x,double y) => 100*Math.Sqrt(x/y);
                if (!(power>0 && dp>0 && bp>0 && sp>0 && ip>nv && ie>=nv && error<power && de<dp))
                    throw new InvalidDataException("Invalid walk buffer or reference.");
                var p=eye.position;
                var row=FormattableString.Invariant(
                    $"{k},{p.x:F4},{p.y:F4},{p.z:F4},{eye.fov:F2},{count},{Percent(error,power):F4},{Percent(de,dp):F4},{Percent(ie-nv,ip-nv):F4},{Percent(nv,ip-nv):F4},{Percent(be,bp):F4},{Percent(se,sp):F4}");
                csv.AppendLine(row);
                Debug.Log("Lab09 pose "+row);
                File.WriteAllText($"{WalkOutput}/quality.csv",csv.ToString());
            }
        }
        finally
        {
            ball.position=center;
            study.lamp.position=lamp;
            camera.transform.SetPositionAndRotation(position,rotation);
            camera.fieldOfView=fov;
            study.Restart();
            Object.DestroyImmediate(copy);
        }
        Debug.Log("Lab09 quality complete.");
    }
}
