// The ceiling emitter is horizontal. The orthographic map below it stores
// the highest surface at each xz. Only solid, vertically extruded buildings.
Texture2D<float> Roof;
SamplerState samplerRoof;
StructuredBuffer<float4> Facets;
float4 Panel;  // centre xz, half size xz
float4 Layout; // receiver columns, rows, width of each tile, height of each tile
int FaceCount;
float Power;

void receiver(uint index,float2 uv,out float3 p,out float3 n)
{
    float2 s=uv*2-1;
    if(index==0){p=float3(s.x,.008,s.y);n=float3(0,1,0);}
    else if(index==1){p=float3(s.x,s.y+1,1);n=float3(0,0,-1);}
    else if(index<4){float x=index==2?-1:1;p=float3(x,s.y+1,s.x);n=float3(-x,0,0);}
    else
    {
        uint j=(index-4)*3;
        float3 u=Facets[j+1].xyz,v=Facets[j+2].xyz;
        p=Facets[j].xyz+u*uv.x+v*uv.y;
        n=normalize(cross(v,u));
    }
}

bool atlasAt(uint2 cell,out float3 p,out float3 n)
{
    uint2 size=(uint2)Layout.zw;
    uint side=(uint)Layout.x/4;
    uint index=cell.x/side;
    float2 uv=float2(cell.x%side,cell.y)/(side-1);
    if(cell.y>=side)
    {
        cell.y-=side;
        index=4+cell.x/size.x+(cell.y/size.y)*((uint)Layout.x/size.x);
        uv=(float2)(cell%size)/(size-1);
        if(index>=4u+(uint)FaceCount){p=n=0;return false;}
    }
    receiver(index,uv,p,n);
    return true;
}

struct Inputs { float4 v[4]; };
float flux(float3 v,float3 normal)
{
    float r=max(1e-6,dot(v,v));
    return max(0,dot(normal,v))*max(0,v.y)/(r*r);
}

// Pool coarse visibility, clearance, proximity and directional observations.
// No diagram of the city, fixed light poses or teacher values are model inputs.
Inputs gatherCity(float3 p,float3 n,out float open)
{
    float3 l=float3(Panel.x,2,Panel.y)-p;
    float4 a=0,b=0,c=0;
    float weight=0;
    [loop] for(uint j=0;j<16;j++)
    {
        float2 k=(float2(j%4,j/4)-1.5)*.5;
        float3 v=l+float3(k.x*Panel.z,0,k.y*Panel.w);
        float w=flux(v,n);
        weight+=w;
        float margin=-2,along=0;
        [unroll] for(uint m=0;m<14;m++)
        {
            float t=(m+.5)/14;
            t=t*(.34+.52*t);
            float3 q=p+v*t+n*.0025;
            float roof=Roof.SampleLevel(samplerRoof,q.xz*.5+.5,0);
            float d=roof-q.y;
            along=d>margin?t:along;
            margin=max(margin,d);
        }
        float hard=margin>0?0:1;
        float soft=saturate(.5-margin/(.035+.34*along));
        a+=w*float4(hard,soft,saturate(.5-(margin+.03)/.12),saturate(.5-(margin-.03)/.12));
        b+=w*float4(along,along*hard,saturate(margin*3),saturate(-margin*4));
        c+=w*soft*float4(k.x,k.y,abs(k.x),abs(k.y));
    }
    float inv=1/max(weight,1e-6);
    Inputs r;
    r.v[0]=a*inv;
    r.v[1]=b*inv;
    r.v[2]=c*inv;
    r.v[3]=float4(p.y,length(l.xz),n.y,dot(normalize(l),n));
    open=weight*Panel.z*Panel.w/(4*3.14159265);
    return r;
}
