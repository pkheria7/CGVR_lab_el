// Gradient skybox with sun disc; exposure and haze are driven by the ash level.
Shader "VolcanoScope/SkyGradient"
{
    Properties
    {
        _TopColor("Zenith", Color) = (0.22, 0.42, 0.72, 1)
        _HorizonColor("Horizon", Color) = (0.80, 0.84, 0.88, 1)
        _BottomColor("Below Horizon", Color) = (0.075, 0.08, 0.095, 1)
        [HDR] _SunColor("Sun", Color) = (6, 5.4, 4.6, 1)
        _SunSize("Sun Size", Range(0.001, 0.1)) = 0.012
        _HazeColor("Ash Haze", Color) = (0.5, 0.42, 0.33, 1)
        _Haze("Haze", Range(0, 1)) = 0
        _Exposure("Exposure", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _TopColor, _HorizonColor, _BottomColor, _SunColor, _HazeColor;
            float _SunSize, _Haze, _Exposure;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.dir = v.positionOS.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 col = y > 0 ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(y), 0.55)) : lerp(_HorizonColor.rgb * 0.8, _BottomColor.rgb, smoothstep(0.0, 0.25, -y));
                float3 L = _MainLightPosition.xyz;
                float s = dot(d, L);
                float disk = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, s);
                float glow = pow(saturate(s), 48.0) * 0.35 + pow(saturate(s), 6.0) * 0.08;
                col += _SunColor.rgb * (disk * (1.0 - _Haze * 0.85) + glow) * 0.5;
                col = lerp(col, _HazeColor.rgb, _Haze * (1.0 - 0.5 * saturate(y)));
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
