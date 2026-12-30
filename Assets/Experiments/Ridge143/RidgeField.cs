using System;
using UnityEngine;
using Yuan.Valley141;
using static UnityEngine.Mathf;

namespace Yuan.Ridge143
{
// Controlled slice of the 14.1 inventory, columns 18..29 and rows 17..19.
// The camera translates along X. Only the centre view is used to bake the profiles.
internal sealed partial class RidgeField : IDisposable
{
    internal const float Centre=332, Eye=20, Distance=740;
    internal const int Samples=32;
    const int Count=36*17, Resolution=256;
    internal int Trees {get; private set;}
    internal int Protected {get; private set;}
    internal int Switches {get; private set;}
    internal int Reversals {get; private set;}
    internal Mesh Merged {get; private set;}
    internal Mesh Landscape {get; private set;}
    Mesh reference;
    readonly int load;

    struct Card
    {
        internal float x,y,z,h,w,spread,tone;
        internal int type;
        internal Color color;
        internal void Emit(Model mesh,int slot)
        {
            mesh.tag=new Vector4(x,w,y,h);
            mesh.end=new Vector4(slot+.5f,type,spread,tone);
            mesh.Quad(new Vector3(x-w,y,z),new Vector3(x-w,y+h,z),
                      new Vector3(x+w,y+h,z),new Vector3(x+w,y,z),color);
        }
    }

    // One static R8 profile per card and a tiny dynamic state strip. No per-tree
    // transforms, material instances or new meshes while travelling.
    readonly Card[] cards=new Card[Count];
    readonly int[] order=new int[Count];
    readonly byte[] heights=new byte[Count*Samples], states=new byte[Count];
    readonly float[] proxy=new float[Count*Samples], fitted=new float[Count*Samples];
    readonly float[] score=new float[Count];
    readonly bool[] changed=new bool[Count];
    readonly float[,] treeTop=new float[2,Resolution+1];
    readonly Texture2D atlas,state;
    float[] horizon,alternate;
    int previous=-1;
    float lastX,lastFocus;
    int lastWidth;
    internal RidgeField(int density)
    {
        load=ForestField.Loads[density+1];
        for(int t=0;t<2;t++)
        for(int i=0;i<=Resolution;i++)
            treeTop[t,i]=Top((float)i/Resolution,t,0,0);
        Merged=MakeCards(false);
        Landscape=MakeLand();
        atlas=Texture(Samples,Count,FilterMode.Bilinear,heights);
        state=Texture(Count,1,FilterMode.Point,states);
    }
    static Texture2D Texture(int w,int h,FilterMode filter,byte[] pixels)
    {
        var tex=new Texture2D(w,h,TextureFormat.R8,false,true){filterMode=filter,wrapMode=TextureWrapMode.Clamp};
        tex.LoadRawTextureData(pixels);
        tex.Apply(false,h>1);
        return tex;
    }
    internal void Bind(Material m)
    {
        m.SetTexture("_Profile",atlas);
        m.SetTexture("_Protection",state);
    }
    internal Mesh Reference()
    {
        if(!reference)reference=MakeCards(true);
        return reference;
    }
    // Same clipping functions as Grove.shader, inverted just once at load.
    static float Top(float x,int type,float spread,float tone)
    {
        float tooth=Abs(Repeat(x*2.35f+tone,1)-.5f)*2;
        float offset=.18f*tooth-.042f*Cos(x*11);
        for(int i=192;i>=0;i--){
            float y=i/192f;
            float r=type==1 ? (y<.31f?.063f:Min(.98f-.16f*Abs(y-.63f),Min(.18f+2.7f*(y-.31f),3.7f*(1-y))))
                : (y<.17f?.082f:Max(.075f,1.17f-1.10f*y-.175f*Repeat(4.5f*y,1)));
            if(spread>.001f){
                float a=Clamp01((y+offset-.89f)/.12f);
                float c=(.9f-.18f*Abs(Repeat(y*3+tone,1)-.5f))*(1-a*a*(3-2*a));
                r=Lerp(r,c,spread);
            }
            if(r>=Abs(x)+.0002f)return y;
        }
        return -1;
    }
    static Card Place(Vector2 site,ForestField.Tree tree,float w,int id,int cx,int cz)
    {
        if(id%8>=4)site=new Vector2(site.y,site.x);
        float x=cx+(id%2==1?-site.x:site.x)+id%11*.29f-1.45f;
        float z=cz+(id%4>=2?-site.y:site.y)+id%13*.23f-1.38f;
        return new Card{x=x,z=z,y=Scenery.Hill(x,z),h=tree.h,w=w,type=tree.type,color=tree.color,
            tone=Repeat((.44f*x+.31f*z)*.763f+id*.431f,1),spread=Clamp01((w-tree.width)*.62f)};
    }
    Mesh MakeCards(bool individual)
    {
        var mesh=new Model(true);
        var stands=new ForestField.Stand[12];
        int first=0,used=0;
        for(int row=17;row<=19;row++)
        for(int col=18;col<30;col++){
            int kind=(col/4*11+row/5*17+col*row/53)%6;
            int extra=(row*32+col)*457%1024<load%1024?1:0;
            int variant=kind*2+extra;
            var stand=stands[variant]??(stands[variant]=new ForestField.Stand(load/1024+extra,kind));
            stand.Describe();
            int cx=40*col-608,cz=20+row*40,ax=(cx+8000)/40;
            int id=(ax*173+row*251+ax*row*31)%257;
            if(!individual){
                Trees+=stand.trees.Length;
                for(int j=0;j<stand.trees.Length;j++){
                    var t=stand.trees[j];var p=stand.parents[j];
                    if(p.w<0)continue;
                    int slot=first+t.cluster+1;
                    cards[slot]=Place(new Vector2(p.x,p.y),t,p.w,id,cx,cz);
                    order[used++]=slot;
                }
            }
            for(int j=0;j<stand.trees.Length;j++){
                var t=stand.trees[j];
                var tree=Place(t.site,t,t.width,id,cx,cz);
                if(individual)tree.Emit(mesh,first+t.cluster+1);
                else Bake(first+t.cluster+1,tree);
            }
            first+=17;
        }
        if(!individual){
            // All cards are parallel and the camera only translates. Keep one
            // shared draw, with the original emission order for equal depths.
            if(used!=Count)throw new InvalidOperationException("Missing canopy cards");
            var ordinal=new int[Count];
            for(int i=0;i<Count;i++)ordinal[order[i]]=i;
            Array.Sort(order,(a,b)=>{
                int depth=cards[b].z.CompareTo(cards[a].z);
                return depth!=0?depth:ordinal[a]-ordinal[b];
            });
            foreach(int i in order)cards[i].Emit(mesh,i);
            for(int i=0;i<Count;i++){
                var c=cards[i];
                if(c.h<=0)throw new InvalidOperationException("The ridge requires a populated plot.");
                float scale=1/c.z;
                for(int j=0;j<Samples;j++){
                    int k=i*Samples+j;
                    float a=Top((j+.5f)*2/Samples-1,c.type,c.spread,c.tone);
                    proxy[k]=a<0?-1e4f:(c.y-Eye+c.h*a)*scale;
                    fitted[k]=heights[k]==0?-1e4f:(c.y-Eye+c.h*(heights[k]-1)/254)*scale;
                    if(c.spread<=.001f)fitted[k]=proxy[k];
                }
            }
        }
        return mesh.Finish(individual?"Ridge individual":"Ridge merged",true);
    }
    void Bake(int slot,Card t)
    {
        var c=cards[slot];
        float ratio=c.z/t.z;
        float mid=Centre+(t.x-Centre)*ratio;
        for(int j=0;j<Samples;j++){
            float x=c.x+c.w*((j+.5f)*2/Samples-1);
            float u=Abs((x-mid)/(t.w*ratio));
            if(u>1)continue;
            float y=treeTop[t.type==1?1:0,RoundToInt(u*Resolution)];
            if(y<0)continue;
            float local=(Eye+(t.y-Eye+t.h*y)*ratio-c.y)/c.h;
            if(local<0)continue;
            int k=slot*Samples+j;
            heights[k]=(byte)Max(heights[k],1+RoundToInt(254*Clamp01(local)));
        }
    }
    static Mesh MakeLand()
    {
        var m=new Model(true);
        m.end=new Vector4(-2,0,0,0);
        m.Quad(new Vector3(-700,-800,1280),new Vector3(-700,900,1280),
               new Vector3(1500,900,1280),new Vector3(1500,-800,1280),Color.white);
        m.end=new Vector4(-1,0,0,0);
        Vector3 Point(float x,float z)=>new Vector3(x,Scenery.Hill(x,z),z);
        for(int z=680;z<800;z+=4)
        for(int x=92;x<572;x+=4)
            m.Quad(Point(x,z),Point(x,z+4),Point(x+4,z+4),Point(x+4,z),Color.white);
        // Continue the near slope down to the valley floor. Its upper edge
        // shares the same vertices as the terrain so it cannot change the skyline.
        m.end=new Vector4(-1.25f,0,0,0);
        for(int x=92;x<572;x+=4)
            m.Quad(new Vector3(x,-200,560),Point(x,680),Point(x+4,680),
                   new Vector3(x+4,-200,560),Color.white);
        return m.Finish("Ridge terrain",true);
    }
    // Project the proxy and its alternate onto two 1D horizons. Compare against
    // BOTH to catch falsely filled sky as well as crowns that are missing.
    // These decisions never feed back into the horizons.
    internal void Select(int mode,float cam,int width,float focus,bool reset)
    {
        Switches=Reversals=0;
        bool fresh=reset||previous!=mode||lastWidth!=width||lastFocus!=focus;
        if(!fresh&&lastX==cam)return;
        previous=mode;lastX=cam;lastFocus=focus;lastWidth=width;
        Protected=0;
        if(mode==0||mode==4)return;
        if(mode==3||mode==5){
            // Both the route and the projection envelope are fixed. Scrubbing
            // never needs to rebuild the selection or upload a new texture.
            if(route==null)BuildRoute();
            Protected=SkyCount+(mode==3?OverlapCount:0);
            if(fresh){
                for(int i=0;i<Count;i++)states[i]=mode==5&&route[i]==Overlap?(byte)0:route[i];
                Upload();
            }
            return;
        }
        Score(cam,width,focus);
        for(int i=0;i<Count;i++){
            bool was=!fresh&&states[i]!=0;
            float limit=mode==2&&was?3f:1f;
            bool protect=cards[i].spread>.001f&&score[i]<=limit;
            bool toggled=!fresh&&was!=protect;
            if(toggled){
                Switches++;
                if(changed[i])Reversals++;
            }
            changed[i]=toggled;
            states[i]=protect?(byte)255:(byte)0;
            if(protect)Protected++;
        }
        if(fresh||Switches!=0)Upload();
    }
    void Upload()
    {
        state.LoadRawTextureData(states);
        state.Apply(false,false);
    }
    void Score(float cam,int width,float focus)
    {
        int n=Min(width,768);
        if(horizon==null||horizon.Length!=n){
            horizon=new float[n];alternate=new float[n];
        }
        for(int j=0;j<n;j++)horizon[j]=alternate[j]=-1e3f;
        float f=focus*n/width;
        for(int pass=0;pass<2;pass++)
        for(int i=0;i<Count;i++){
            var c=cards[i];
            float scale=f/c.z,edge=(c.x-c.w-cam)*scale+n*.5f-.5f;
            float size=2*c.w*scale;
            int start=Max(0,CeilToInt(edge)),end=Min(n-1,FloorToInt(edge+size));
            float step=Samples/size,min=1e3f;
            int b=i*Samples;
            for(int x=start;x<=end;x++){
                int k=b+Min(Samples-1,(int)((x-edge)*step));
                if(pass==0){
                    horizon[x]=Max(horizon[x],proxy[k]);
                    alternate[x]=Max(alternate[x],fitted[k]);
                }else{
                    min=Min(min,Min(horizon[x]-proxy[k],alternate[x]-fitted[k]));
                    if(min<=0)break;
                }
            }
            if(pass==1)score[i]=min*focus;
        }
    }
    public void Dispose()
    {
        foreach(UnityEngine.Object o in new UnityEngine.Object[]{Merged,Landscape,reference,atlas,state})
            if(o)UnityEngine.Object.Destroy(o);
    }
}
}
