using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Same path-traced reference and coverage test as 07. Only indirect
    // lighting has a separate noise estimate in Capture.
    public static void CheckField()
    {
        OpenLiveTest();
        Directory.CreateDirectory(FieldOutput);
        var study=LiveLighting.Find();
        var ball=study.surfaces[6].transform;
        var center=ball.position;
        var lamp=study.lamp.position;
        var csv=new StringBuilder("frame,version,side,pixels,full_raw_pct,direct_raw_pct,indirect_corrected_pct,indirect_noise_pct\n");
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBAHalf,false,true);
        int[] sides={LiveLighting.DefaultGrid,64,80,96,128};
        var grids=new LiveLighting[sides.Length];
        try
        {
            for(int k=0;k<sides.Length;k++) grids[k]=new LiveLighting(study,sides[k],true,k!=0);
            for (int frame=0;frame<MovieFrames;frame+=MovieFrames/8)
            {
                float phase=frame/(float)MovieFrames;
                LiveLighting.Pose(phase,out var l,out var s);
                ball.position=new Vector3(s.x,center.y,s.y);
                study.lamp.position=new Vector3(l.x,lamp.y,l.y);
                Capture(out int side,out var mean,out var noise);
                if (side!=Resolution) throw new InvalidDataException("Resolution mismatch.");
                foreach (var grid in grids)
                {
                    grid.Render(phase,LiveLighting.Pass.Linear);
                    ReadFrame(grid,copy);
                    var full=copy.GetPixels();
                    grid.Render(phase,LiveLighting.Pass.Indirect);
                    ReadFrame(grid,copy);
                    var bounce=copy.GetPixels();
                    int count=0;
                    double error=0,power=0,de=0,dp=0,ie=0,ip=0,nv=0;
                    for (int i=0;i<mean.Length;i++)
                    {
                        int f=0;
                        while (f<8 && mean[i].Coverage(f)!=64) f++;
                        if (f==8) continue;
                        count++;
                        var pred=new Vector3(full[i].r,full[i].g,full[i].b);
                        var ind=new Vector3(bounce[i].r,bounce[i].g,bounce[i].b);
                        var total=mean[i].direct+mean[i].indirect;
                        error+=(pred-total).sqrMagnitude;
                        power+=total.sqrMagnitude;
                        de+=(pred-ind-mean[i].direct).sqrMagnitude;
                        dp+=mean[i].direct.sqrMagnitude;
                        ie+=(ind-mean[i].indirect).sqrMagnitude;
                        ip+=mean[i].indirect.sqrMagnitude;
                        nv+=noise[i].sqrMagnitude;
                    }
                    double Percent(double x,double y) => 100*Math.Sqrt(x/y);
                    if (!(power>0 && dp>0 && ip>nv && ie>=nv && error<power && de<dp))
                        throw new InvalidDataException("Invalid field or reference.");
                    var row=FormattableString.Invariant(
                        $"{frame},{(grid.field ? "08":"07")},{grid.side},{count},{Percent(error,power):F4},{Percent(de,dp):F4},{Percent(ie-nv,ip-nv):F4},{Percent(nv,ip-nv):F4}");
                    csv.AppendLine(row);
                    if (!grid.field || grid.side==LiveLighting.FieldSize) Debug.Log("Lab08 pose "+row);
                }
                File.WriteAllText($"{FieldOutput}/quality.csv",csv.ToString());
            }
        }
        finally
        {
            foreach(var grid in grids) grid?.Dispose();
            ball.position=center;
            study.lamp.position=lamp;
            study.Restart();
            Object.DestroyImmediate(copy);
        }
        Debug.Log("Lab08 quality complete.");
    }
}
