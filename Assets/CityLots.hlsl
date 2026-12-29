// Visibility of a segment against the solid building footprints.
// Blocks is the lot grid. Facets are in StressGeometry.CityMesh order.
int2 Blocks;
#ifdef AVENUE
int2 RoadGap; // first empty row and number of empty rows
#endif
bool blocked(float3 p,float3 d)
{
    float2 inv=1.0/float2(abs(d.x)<1e-7?1e-7:d.x,abs(d.z)<1e-7?1e-7:d.z);
    int2 stepDir=int2(d.x>=0?1:-1,d.z>=0?1:-1);
    float2 stride=2.0/float2(Blocks);
    int2 cell=clamp(int2((p.xz+1)/stride),0,Blocks-1);
    float2 edge=(stride*(cell+max(stepDir,0))-1-p.xz)*inv;
    #ifdef AVENUE
    int limit=Blocks.x+Blocks.y;
    #else
    const int limit=68;
    #endif
    [loop] for(int j=0;j<limit;j++)
    {
        int row=cell.y;
        bool occupied=true;
        #ifdef AVENUE
        occupied=row<RoadGap.x || row>=RoadGap.x+RoadGap.y;
        if(row>=RoadGap.x+RoadGap.y)row-=RoadGap.y;
        #endif
        if(occupied)
        {
            uint off=((row*Blocks.x+cell.x)*5+4)*3;
            float3 a=Facets[off].xyz;
            float2 low=(a.xz-p.xz)*inv,high=low+(Facets[off+1].xz+Facets[off+2].xz)*inv;
            float2 nearT=min(low,high),farT=max(low,high);
            float start=max(0,max(nearT.x,nearT.y));
            if(start<min(farT.x,farT.y) && p.y+d.y*start<a.y) return true;
        }
        if(min(edge.x,edge.y)>1) break;
        if(edge.x<edge.y){cell.x+=stepDir.x;edge.x+=stride.x*abs(inv.x);}
        else {cell.y+=stepDir.y;edge.y+=stride.y*abs(inv.y);}
        if(any(cell<0) || any(cell>=Blocks)) break;
    }
    return false;
}
