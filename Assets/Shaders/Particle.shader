// Procedural soft particle (no textures): disc falloff broken up by world-space fBm for billowing volumes.
Shader "VolcanoScope/Particle"
{
    Properties
    {
        [HDR] _Color("Tint", Color) = (1, 1, 1, 1)
        _NoiseAmount("Noise Breakup", Range(0, 1)) = 0.5
        _NoiseScale("Noise Scale", Float) = 0.04
        _Shade("Fake Top Lighting", Range(0, 1)) = 0.5
        _Procedural("Procedural Disc (0 = vertex alpha only)", Range(0, 1)) = 1
        _FogAmount("Fog Amount", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "VSCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _NoiseAmount, _NoiseScale, _Shade, _Procedural, _FogAmount, _SrcBlend, _DstBlend;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.color = v.color; o.uv = v.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 c = i.color * _Color;
                float alpha = c.a;
                if (_Procedural > 0.5)
                {
                    float r = length(i.uv * 2.0 - 1.0);
                    float disc = 1.0 - smoothstep(0.25, 1.0, r);
                    float n = VS_ValueNoise(i.positionWS * _NoiseScale + float3(0, -_Time.y * 0.08, 0)) * 0.75 + 0.125; // one octave: particles are overdraw-bound
                    alpha *= saturate(disc * (1.0 + (n - 0.5) * 2.0 * _NoiseAmount));
                    c.rgb *= lerp(1.0, 0.6 + 0.55 * i.uv.y, _Shade) * (0.85 + 0.3 * n);
                }
                // Additive (One One) particles fade toward black in fog; alpha-blended ones toward fog colour.
                float fogF = lerp(1.0, i.fog, _FogAmount);
                c.rgb = (_DstBlend == 1.0) ? c.rgb * fogF : MixFog(c.rgb, fogF);
                if (_DstBlend == 1.0) return half4(c.rgb * alpha, 1);
                return half4(c.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
