// Emissive animated lava / magma: domain-warped fBm + Voronoi crust plates over bright HDR orange.
Shader "VolcanoScope/Lava"
{
    Properties
    {
        [HDR] _HotColor("Hot Colour", Color) = (9, 2.4, 0.35, 1)
        _CrustColor("Crust Colour", Color) = (0.07, 0.035, 0.025, 1)
        _Intensity("Intensity", Float) = 1
        _Scale("Noise Scale", Float) = 0.08
        _Speed("Flow Speed", Float) = 0.35
        _CrustAmount("Crust Amount", Range(0, 1)) = 0.75
        [KeywordEnum(World, Ribbon, Vertical)] _Mode("Mapping", Float) = 0
        _FrontDist("Front Distance (ribbon)", Float) = 0
        _EdgeGlow("Leading Edge Glow", Float) = 3
        _FillY("Fill Level (vertical)", Float) = 10000
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "VSCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _HotColor, _CrustColor;
        float _Intensity, _Scale, _Speed, _CrustAmount, _FrontDist, _EdgeGlow, _FillY;
        CBUFFER_END
        #include "VSLitPasses.hlsl"

        half3 LavaColor(float3 posWS, float2 uv)
        {
            float t = _Time.y * _Speed;
            float3 q;
            float age = 1.0;
        #if defined(_MODE_RIBBON)
            q = float3(uv.x * _Scale - t, uv.y * 2.2, t * 0.15);
            age = saturate(0.55 + (_FrontDist - uv.x) / 160.0);
        #elif defined(_MODE_VERTICAL)
            q = float3(posWS.x * _Scale, posWS.y * _Scale * 0.6 - t * 1.5, posWS.z * _Scale);
        #else
            q = float3(posWS.xz * _Scale + float2(sin(t * 0.3), cos(t * 0.27)) * 0.6, t * 0.2);
        #endif
            // domain warping
            float3 w = float3(VS_Fbm(q + float3(0.0, 0.0, t * 0.1), 3), VS_Fbm(q + float3(5.2, 1.3, t * 0.1), 3), 0.0);
            float f = VS_Fbm(q + 2.2 * w, 4);
            float edge = VS_VoronoiEdge(q.xy * 1.6 + w.xy * 1.3);
            float plates = smoothstep(0.04, 0.16, edge) * smoothstep(0.35, 0.6, f + 0.1);
            float crust = plates * _CrustAmount * age;
            half3 col = lerp(_HotColor.rgb, _CrustColor.rgb, crust);
            col += _HotColor.rgb * smoothstep(0.68, 0.85, f) * 0.6;           // hot upwelling spots
        #if defined(_MODE_RIBBON)
            float side = abs(uv.y * 2.0 - 1.0);
            col = lerp(col, _CrustColor.rgb * 1.5, smoothstep(0.75, 1.0, side));   // cooled levees
            float front = saturate(1.0 - (_FrontDist - uv.x) / 12.0);
            col += _HotColor.rgb * front * _EdgeGlow;                           // bright leading edge
        #endif
        #if defined(_MODE_VERTICAL)
            float fill = smoothstep(_FillY + 6.0, _FillY - 6.0, posWS.y);
            col = lerp(_CrustColor.rgb * 0.6 + _HotColor.rgb * 0.02, col, fill);
            col *= 0.85 + 0.25 * sin(_Time.y * 3.0 + posWS.y * 0.15);
        #endif
            return col * _Intensity;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VSVert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _VS_CUTAWAY
            #pragma shader_feature_local _MODE_WORLD _MODE_RIBBON _MODE_VERTICAL
            half4 frag(VSVaryings i) : SV_Target
            {
                VS_APPLY_CLIP(i.positionWS);
                half3 col = LavaColor(i.positionWS, i.uv);
                // emissive surfaces only fog half as much as lit ones
                return half4(MixFog(col, i.fogFactor * 0.5 + 0.5), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex VSDepthVert
            #pragma fragment VSDepthFrag
            #pragma multi_compile _ _VS_CUTAWAY
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex VSDepthNormalsVert
            #pragma fragment VSDepthNormalsFrag
            #pragma multi_compile _ _VS_CUTAWAY
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
