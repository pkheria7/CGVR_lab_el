// Glowing evacuation route with animated chevrons; closed links render greyed and struck out.
Shader "VolcanoScope/RouteLine"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.25, 1.8, 0.7, 1)
        _Speed("Arrow Speed", Float) = 8
        _Spacing("Arrow Spacing", Float) = 16
        _Closed("Closed", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Speed, _Spacing, _Closed;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float along = i.uv.x;
                float across = i.uv.y * 2.0 - 1.0;
                float edgeFade = 1.0 - smoothstep(0.6, 1.0, abs(across));
                if (_Closed > 0.5)
                {
                    float dash = step(0.45, frac(along / 7.0));
                    float x = frac(along / 18.0);
                    float strike = 1.0 - smoothstep(0.02, 0.07, min(abs(x - 0.5 - across * 0.12), abs(x - 0.5 + across * 0.12)));
                    half3 grey = half3(0.35, 0.35, 0.37) * dash * edgeFade;
                    half3 red = half3(2.0, 0.15, 0.1) * strike * step(abs(across), 0.95);
                    return half4(grey + red, 1);
                }
                float local = frac((along - _Time.y * _Speed) / _Spacing);
                float chevron = abs(local - 0.5 - abs(across) * 0.18);
                float arrow = (1.0 - smoothstep(0.025, 0.07, chevron)) * step(abs(across), 0.85);
                float core = exp(-across * across * 5.0);
                return half4(_Color.rgb * (0.22 * core * edgeFade + arrow * 1.1), 1);
            }
            ENDHLSL
        }
    }
}
