// Hình vẽ bằng toán (không cần texture) cho particle: chấm mềm, vòng tròn, sao 4 cánh. Cộng sáng (Additive).
// Màu và độ mờ lấy từ Vertex Color của particle (Start Color / Color over Lifetime).
Shader "RAC/FX/Procedural_Additive"
{
    Properties
    {
        [Enum(Dot,0,Ring,1,Star,2)] _Shape ("Shape", Float) = 0
        _Intensity ("Intensity", Float) = 2
        _Falloff ("Dot Falloff", Range(0.5, 8)) = 2
        _RingRadius ("Ring Radius", Range(0.1, 1)) = 0.8
        _RingWidth ("Ring Width", Range(0.01, 0.5)) = 0.12
        _StarSharpness ("Star Sharpness", Range(5, 120)) = 40
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Intensity;
                float _Falloff;
                float _RingRadius;
                float _RingWidth;
                float _StarSharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float d = length(p);
                float mask;

                if (_Shape < 0.5)
                {
                    // Chấm mềm
                    mask = pow(saturate(1.0 - d), _Falloff);
                }
                else if (_Shape < 1.5)
                {
                    // Vòng tròn mảnh
                    float band = saturate(1.0 - abs(d - _RingRadius) / _RingWidth);
                    mask = band * band;
                }
                else
                {
                    // Sao 4 cánh: hai tia chéo + lõi sáng
                    float2 a = abs(p);
                    float arms = saturate(1.0 - a.x * a.y * _StarSharpness) * pow(saturate(1.0 - d), 1.5);
                    float core = pow(saturate(1.0 - d), 5.0) * 1.5;
                    mask = max(arms * arms, core);
                }

                mask *= i.color.a * _Intensity;
                return half4(i.color.rgb * mask, 0.0);
            }
            ENDHLSL
        }
    }
}
