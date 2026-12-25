// Tia thiên nhiên: thớ sáng như nhựa cây chảy dọc tia, mép tan mềm. Shape 1 = đốm tròn ở mắt, 2 = lửa ở điểm chạm đất.
Shader "RAC/FX/Nature_Beam"
{
    Properties
    {
        [Enum(Beam,0,Orb,1,Flare,2)] _Shape ("Shape", Float) = 0
        _Color ("Color", Color) = (0.3, 0.6, 0.3, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Intensity ("Intensity", Float) = 1
        _Additive ("Additive", Range(0, 1)) = 0.55
        _Flow ("Flow Speed", Float) = 3.5
        _Strands ("Strands", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape, _Alpha, _Intensity, _Additive, _Flow, _Strands;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + 1), f.x), f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float mask;
                if (_Shape > 1.5)
                {
                    float2 p = i.uv * 2 - 1;
                    float r = length(p);
                    float2 dir = p / max(r, 0.001);
                    float t = _Time.y * _Flow;
                    // Mép cháy lởm chởm: nhiễu theo hướng, trôi ra ngoài.
                    float tongue = Noise(dir * 3.2 + float2(r * 2.5 - t * 1.3, t * 0.7)) * 0.65 + Noise(dir * 7 + float2(-t * 2.1, r * 4)) * 0.35;
                    float body = saturate(1 - r / (0.35 + 0.65 * tongue));
                    mask = pow(body, 1.6) * 0.75 + pow(saturate(1 - r), 7) * 0.9;
                    mask *= saturate((1 - r) * 5);
                }
                else if (_Shape > 0.5)
                {
                    float r = length(i.uv * 2 - 1);
                    mask = pow(saturate(1 - r), 1.8);
                }
                else
                {
                    float x = i.uv.y * 2 - 1, along = i.uv.x * 9;
                    float wave = (Noise(float2(along * 0.8 - _Time.y * _Flow, 3.7)) - 0.5) * 0.35;
                    float body = pow(saturate(1 - abs(x + wave * 0.6)), 1.5);
                    float strand = Noise(float2(along * 1.6 - _Time.y * _Flow * 2.2, (x + wave) * _Strands + 11));
                    mask = body * lerp(0.55, 1.35, strand);
                    mask *= smoothstep(0, 0.015, i.uv.x) * (1 - 0.35 * i.uv.x);
                }
                mask = saturate(mask) * _Alpha;
                return half4(_Color.rgb * mask * _Intensity, mask * _Color.a * (1 - _Additive));
            }
            ENDHLSL
        }
    }
}
