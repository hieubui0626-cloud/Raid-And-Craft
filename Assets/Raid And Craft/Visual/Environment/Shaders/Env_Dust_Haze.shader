// Lớp sương bụi mỏng nằm sát mặt đất (kiểu bụi bốc trên đường đất).
// 1 quad phủ vùng rải; mask R (bake từ lối đi) quyết định chỗ nào có bụi, noise 2 tầng trôi theo gió quyết định mảng.
// Màu theo màu nắng của scene (_LightInfluence) nên tự đổi theo tâm trạng. Không cần Depth Texture, chỉ 1 lớp overdraw.
Shader "RAC/Env/Dust_Haze"
{
    Properties
    {
        _MaskTex ("Mask (R) - chỗ có bụi", 2D) = "white" {}
        [HDR] _Color ("Màu", Color) = (1, 0.93, 0.8, 0.5)
        _Density ("Mật độ", Range(0, 2)) = 0.4
        _NoiseScale ("Kích thước mảng (1/m)", Range(0.02, 1)) = 0.12
        _NoiseContrast ("Tương phản mảng", Range(0.5, 6)) = 2.5
        _Scroll ("Trôi (m/s)", Vector) = (0.4, 0.15, 0, 0)
        _LightInfluence ("Theo màu nắng", Range(0, 1)) = 0.8
        _FadeNear ("Mờ khi gần camera (m)", Float) = 6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Dust"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MaskTex_ST;
                half4 _Color;
                half _Density;
                half _NoiseScale;
                half _NoiseContrast;
                float4 _Scroll;
                half _LightInfluence;
                half _FadeNear;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv).r;
                float2 p = (i.positionWS.xz + _Scroll.xy * _Time.y) * _NoiseScale;
                float n = VNoise(p) * 0.6 + VNoise(p * 2.3 + 7.1) * 0.4;
                n = saturate((n - 0.35) * _NoiseContrast);
                half near = saturate(distance(_WorldSpaceCameraPos, i.positionWS) / max(_FadeNear, 0.01));
                half a = saturate(mask * n * _Density * near * _Color.a);
                Light l = GetMainLight();
                half3 col = _Color.rgb * lerp(half3(1, 1, 1), l.color, _LightInfluence);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
