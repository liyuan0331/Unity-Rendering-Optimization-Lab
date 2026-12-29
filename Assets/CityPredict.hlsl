#include "CityFeatures.hlsl"
StructuredBuffer<float4> Params;

float predict(Inputs f)
{
    float4 a[4],b[3];
    [unroll] for(uint j=0;j<16;j++)
    {
        float z=Params[64+j/4][j%4];
        [unroll] for(uint i=0;i<4;i++) z+=dot(f.v[i],Params[4*j+i]);
        a[j/4][j%4]=max(0,z);
    }
    [unroll] for(uint k=0;k<12;k++)
    {
        float z=Params[116+k/4][k%4];
        [unroll] for(uint i=0;i<4;i++) z+=dot(a[i],Params[68+4*k+i]);
        b[k/4][k%4]=max(0,z);
    }
    float z=Params[122].x;
    [unroll] for(uint i=0;i<3;i++) z+=dot(b[i],Params[119+i]);
    return saturate(z);
}
