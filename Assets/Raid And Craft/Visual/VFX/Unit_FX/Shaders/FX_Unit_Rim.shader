// Viền sáng quanh nhân vật (Fresnel, cộng sáng). Gắn làm material THỨ HAI của Skinned Mesh Renderer:
// mesh được vẽ thêm một lượt, material gốc và ánh sáng của map không đổi.
Shader "RAC/FX/Unit_Rim"
{
    Properties
    {
        [HDR] _Rim_Color ("Rim Color", Color) = (0.2, 1, 0.9, 1)
        _Power ("Power (lớn = viền mảnh)", Range(0.5, 8)) = 3
        _Top_Bias ("Top Bias (1 = chỉ sáng phía trên)", Range(0, 1)) = 0.5
        _Fill ("Fill (sáng nhẹ cả thân)", Range(0, 0.3)) = 0.02
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend One One
        ZWrite Off
        ZTest LEqual
        Offset -1, -1
        Cull Back

        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Rim_Color;
                half _Power;
                half _Top_Bias;
                half _Fill;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half rim = pow(1.0h - saturate(dot(n, normalize(i.viewWS))), _Power);
                rim *= lerp(1.0h, saturate(n.y * 0.6h + 0.4h), _Top_Bias);
                half3 color = _Rim_Color.rgb * (rim + _Fill);
                color *= ComputeFogIntensity(i.fog); // xa trong sương thì mờ dần, không phát sáng xuyên sương
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
