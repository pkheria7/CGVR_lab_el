#ifndef VS_LIT_PASSES_INCLUDED
#define VS_LIT_PASSES_INCLUDED
// Shared vertex structures + shadow / depth passes for all VolcanoScope opaque shaders.
// Each shader defines its own UnityPerMaterial CBUFFER before including this file.

struct VSAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 color      : COLOR;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct VSVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float4 color      : TEXCOORD2;
    float2 uv         : TEXCOORD3;
    float3 positionOS : TEXCOORD4;
    float  fogFactor  : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

VSVaryings VSVert(VSAttributes v)
{
    VSVaryings o = (VSVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
    o.positionCS = p.positionCS;
    o.positionWS = p.positionWS;
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.color = v.color;
    o.uv = v.uv;
    o.positionOS = v.positionOS.xyz;
    o.fogFactor = ComputeFogFactor(p.positionCS.z);
    return o;
}

struct VSShadowVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

VSShadowVaryings VSShadowVert(VSAttributes v)
{
    VSShadowVaryings o = (VSShadowVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 nWS = TransformObjectToWorldNormal(v.normalOS);
    o.positionWS = posWS;
    o.positionCS = VS_ShadowPositionCS(posWS, nWS);
    return o;
}

half4 VSShadowFrag(VSShadowVaryings i) : SV_Target
{
    VS_APPLY_CLIP(i.positionWS);
    return 0;
}

VSShadowVaryings VSDepthVert(VSAttributes v)
{
    VSShadowVaryings o = (VSShadowVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionWS = posWS;
    o.positionCS = TransformWorldToHClip(posWS);
    return o;
}

half4 VSDepthFrag(VSShadowVaryings i) : SV_Target
{
    VS_APPLY_CLIP(i.positionWS);
    return 0;
}

struct VSNormalVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

VSNormalVaryings VSDepthNormalsVert(VSAttributes v)
{
    VSNormalVaryings o = (VSNormalVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    return o;
}

half4 VSDepthNormalsFrag(VSNormalVaryings i) : SV_Target
{
    VS_APPLY_CLIP(i.positionWS);
    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
}

#endif
