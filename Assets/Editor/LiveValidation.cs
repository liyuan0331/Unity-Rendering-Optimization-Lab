using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Eight poses, including the extremes of the sphere and lamp trajectory.
    public static void CheckLive()
    {
        OpenLiveTest();
        var study=LiveLighting.Find();
        var ball=study.surfaces[6].transform;
        var center=ball.position;
        var lamp=study.lamp.position;
        var csv=new StringBuilder("frame,grid,lamp_x,lamp_z,ball_x,ball_z,pixels,indirect_nrmse_pct,raw_nrmse_pct,noise_pct,contact_pct\n");
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBAHalf,false,true);
        var grids=new LiveLighting[TestGrids.Length];
        try
        {
            for (int i=0;i<grids.Length;i++) grids[i]=new LiveLighting(study,TestGrids[i],true);
            for (int frame=0;frame<MovieFrames;frame+=MovieFrames/8)
            {
                float phase=frame/(float)MovieFrames;
                LiveLighting.Pose(phase,out var l,out var s);
                var images=new Color[grids.Length][];
                for (int k=0;k<grids.Length;k++)
                {
                    grids[k].Render(phase,LiveLighting.Pass.Indirect);
                    ReadFrame(grids[k],copy);
                    images[k]=copy.GetPixels();
                }
                // Only the offline reference needs scene transform edits. Never save them.
                ball.position=new Vector3(s.x,center.y,s.y);
                study.lamp.position=new Vector3(l.x,lamp.y,l.y);
                Capture(out int side,out var mean,out var noise);
                var foot=study.transform.InverseTransformPoint(ball.position-Vector3.up*ball.lossyScale.x*.5f);
                float scale=side*.5f/(foot.z*Mathf.Tan(study.GetComponent<Camera>().fieldOfView*Mathf.Deg2Rad*.5f));
                int cx=Mathf.RoundToInt(side*.5f+scale*foot.x), cy=Mathf.RoundToInt(side*.5f+scale*foot.y);
                for (int k=0;k<grids.Length;k++)
                {
                    double power=0,raw=0,variance=0,nearSignal=0,nearLoss=0;
                    int count=0;
                    for (int i=0;i<mean.Length;i++)
                    {
                        int f=0;
                        while (f<8 && mean[i].Coverage(f)!=64) f++;
                        if (f==8) continue;
                        count++;
                        var c=images[k][i];
                        double loss=(new Vector3(c.r,c.g,c.b)-mean[i].indirect).sqrMagnitude;
                        double v=noise[i].sqrMagnitude;
                        double signal=mean[i].indirect.sqrMagnitude-v;
                        raw+=loss;
                        power+=signal;
                        variance+=v;
                        if (Math.Abs(i%side-cx)<70 && Math.Abs(i/side-cy)<38)
                        {
                            nearSignal+=signal;
                            nearLoss+=loss-v;
                        }
                    }
                    double error=100*Math.Sqrt((raw-variance)/power);
                    if (!(error>0 && error<100 && nearSignal>0 && nearLoss>=0))
                        throw new InvalidDataException("Check live buffers and reference.");
                    var row=FormattableString.Invariant(
                        $"{frame},{grids[k].side},{l.x:F5},{l.y:F5},{s.x:F5},{s.y:F5},{count},{error:F4},{100*Math.Sqrt(raw/power):F4},{100*Math.Sqrt(variance/power):F4},{100*Math.Sqrt(nearLoss/nearSignal):F4}");
                    csv.AppendLine(row);
                    if (grids[k].side==LiveLighting.DefaultGrid) Debug.Log("Lab07 pose "+row);
                }
                File.WriteAllText($"{LiveOutput}/quality.csv",csv.ToString());
            }
        }
        finally
        {
            foreach (var live in grids) live?.Dispose();
            ball.position=center;
            study.lamp.position=lamp;
            study.Restart();
            Object.DestroyImmediate(copy);
        }
        Debug.Log("Lab07 quality check finished.");
    }
}
