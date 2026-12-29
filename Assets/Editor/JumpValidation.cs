using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;
using CityView=CityShadows.View;

public static partial class RegionExperiment
{
    // Match the screenshot pixel, then compare all channels over the entire
    // image. Each destination is independent of every preceding lamp pose.
    static void CheckInstant()
    {
        MeasureWall(true);
        var city=JumpSetup();
        var cam=city.Game.Eye;
        var rt=NativeTarget(cam,839,646,1);
        var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false,true);
        var csv=new StringBuilder("layout,frame,first_red,held_red,rebuilt_red,reference_red,changed_channels,builds_during_jump\n");
        int pixel=((484-430)*839+128)*3;
        byte[] Capture(string file=null)
        {
            cam.Render();ReadEdge(rt,image);
            if(file!=null)File.WriteAllBytes($"{JumpFolder}/{file}.png",image.EncodeToPNG());
            return image.GetRawTextureData();
        }
        try
        {
            foreach(int scene in new[]{1,2,3})
            {
                city.Select(scene);
                var truth=TeacherTarget(city.Field);
                if(!truth.Create())throw new InvalidOperationException();
                try
                {
                    city.Pose(CityShadows.Shot,315/360f);city.Paint();Capture();
                    foreach(int frame in new[]{45,315,135,315,23,187,78,302,159,13,201,97})
                    {
                        city.Display(CityView.Visibility);
                        int builds=city.Sky.Builds;
                        city.Pose(CityShadows.Shot,frame/360f);city.Paint();
                        int extra=city.Sky.Builds-builds;
                        string name=scene==1 && frame==45?"Before":scene==1 && frame==315?"After":null;
                        byte[] first=Capture(name);
                        city.Paint();byte[] held=Capture();
                        city.Sky.Rebuild();city.Paint();byte[] rebuilt=Capture();
                        int changed=0;
                        for(int i=0;i<first.Length;i++)
                            if(first[i]!=held[i] || first[i]!=rebuilt[i])changed++;
                        CityTruth(city,truth);city.BindTexture(truth,TeacherLayout(city.Field));
                        var reference=Capture();
                        csv.AppendLine($"{scene},{frame},{first[pixel]},{held[pixel]},{rebuilt[pixel]},{reference[pixel]},{changed},{extra}");
                        if(extra!=0 || changed!=0)throw new InvalidDataException("Stale lamp or unnecessary rebuild.");
                    }
                }
                finally{city.BindTexture(city.Sky.light);Object.DestroyImmediate(truth);}
            }
            File.WriteAllText($"{JumpFolder}/instant.csv",csv.ToString());
        }
        finally{cam.targetTexture=null;city.Release();Object.DestroyImmediate(image);Object.DestroyImmediate(rt);}
    }
}
