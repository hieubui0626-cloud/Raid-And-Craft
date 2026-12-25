// Lá bay (hạt): hình lá cắt bằng công thức, sáng nhẹ để thấy được trong map tối, không phát sáng.
Shader "RAC/FX/Leaf"
{
    Properties { _Color ("Tint", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Leaf"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; o.color = i.color; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x * 2 - 1, y = i.uv.y;
                float w = 0.46 * pow(saturate(sin(y * 3.14159)), 0.8) * (1.15 - 0.55 * y);
                float shape = smoothstep(0.1, -0.04, abs(x) - w);
                float vein = smoothstep(0.09, 0.02, abs(x)) * 0.35 + smoothstep(0.35, 0.5, abs(frac(y * 6 - abs(x) * 1.6) - 0.5)) * 0.12;
                half4 c = i.color * _Color;
                c.rgb *= 0.55 + vein * 0.7 + 0.35 * saturate(x * 0.8 + 0.4); // một nửa lá tối hơn, như lá cong
                c.a *= shape;
                return c;
            }
            ENDHLSL
        }
    }
}
