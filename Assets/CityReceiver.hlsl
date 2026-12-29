sampler2D _CityDirect;
float4 _CityLayout;
float _CitySplit,_CityRaw;
bool useCity(float x) { return x>=_ScreenParams.x*_CitySplit; }
float cityFetch(float2 pixel)
{
    float2 pair=tex2Dlod(_CityDirect,float4((pixel+.5)/_CityLayout.xy,0,0)).rg;
    return lerp(pair.x,pair.y,_CityRaw);
}
float cityRoom(float index,float2 uv)
{
    float side=_CityLayout.x*.25;
    return cityFetch(float2(index*side,0)+saturate(uv)*(side-1));
}
float cityFacade(uint id,float2 uv)
{
    if(id==1u) return cityRoom(0,uv);
    uint cols=(uint)_CityLayout.x/(uint)_CityLayout.z;
    uint i=id-2u;
    float2 offset=float2(i%cols,i/cols)*_CityLayout.zw;
    return cityFetch(float2(0,_CityLayout.x*.25)+offset+saturate(uv)*(_CityLayout.zw-1));
}
