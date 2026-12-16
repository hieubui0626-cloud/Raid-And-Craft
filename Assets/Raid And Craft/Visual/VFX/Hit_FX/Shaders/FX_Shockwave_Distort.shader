// Sóng xung kích làm méo màn hình: vòng tròn trên particle (billboard) đẩy ảnh phía sau ra ngoài.
// Cần URP Asset bật Opaque Texture. Độ mạnh mờ dần theo alpha của Vertex Color (Color over Lifetime).
// Particle (trong suốt) vẽ trước không bị méo theo, chỉ cảnh đặc (opaque) phía sau bị méo.
Shader "RAC/FX/Shockwave_Distort"
{
    Properties
    {
        _Strength ("Distortion Strength", Range(0, 0.2)) = 0.04
        _RingRadius ("Ring Radius", Range(0.1, 1)) = 0.72
        _RingWidth ("Ring Width", Range(0.02, 0.6)) = 0.26
        [HDR] _RimColor ("Rim Color", Color) = (1, 0.85, 0.5, 1)
        _RimIntensity ("Rim Intensity", Range(0, 3)) = 0.5
        _Chromatic ("Chromatic Split", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Distort"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _RingRadius;
                float _RingWidth;
                half4 _RimColor;
                float _RimIntensity;
                float _Chromatic;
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
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float d = length(p);

                // Dải vòng (mượt hai bên), tắt hẳn ngoài mép quad
                float band = saturate(1.0 - abs(d - _RingRadius) / _RingWidth);
                band = band * band * (3.0 - 2.0 * band);
                band *= step(d, 1.0);

                float fade = i.color.a;
                float2 dir = d > 1e-4 ? p / d : float2(0, 0);

                // Lệch theo hướng toả ra (billboard: uv.x = phải màn hình, uv.y = lên màn hình), giữ tỉ lệ khung hình
                float2 offset = dir * band * _Strength * fade;
                offset.x *= _ScreenParams.y / _ScreenParams.x;

                float2 suv = i.screenPos.xy / i.screenPos.w;
                half3 col;
                col.r = SampleSceneColor(suv - offset * (1.0 + _Chromatic)).r;
                col.g = SampleSceneColor(suv - offset).g;
                col.b = SampleSceneColor(suv - offset * (1.0 - _Chromatic)).b;

                // Viền sáng mảnh ở mép trước của sóng
                float rim = pow(band, 4.0) * _RimIntensity * fade;
                col += _RimColor.rgb * i.color.rgb * rim;

                return half4(col, saturate(band * 1.5) * saturate(fade * 4.0));
            }
            ENDHLSL
        }
    }
}
