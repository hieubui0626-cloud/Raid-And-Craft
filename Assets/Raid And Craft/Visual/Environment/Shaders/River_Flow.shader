// Nước suối chảy theo trục V của mesh (V tăng = xuôi dòng), dành cho URP, camera nhìn từ trên xuống.
// Cần bật Depth Texture và Opaque Texture trong URP Asset.
Shader "RAC/River Flow"
{
    Properties
    {
        [Header(Color)]
        _ShallowColor ("Shallow", Color) = (0.09, 0.22, 0.27, 1)
        _DeepColor ("Deep", Color) = (0.030, 0.085, 0.130, 1)
        _SkyColor ("Sky tint (fresnel)", Color) = (0.11, 0.20, 0.32, 1)
        _FoamColor ("Foam", Color) = (0.30, 0.42, 0.55, 0.6)
        _DepthRange ("Depth for deep colour (m)", Float) = 1.3
        _Clarity ("Clarity", Range(0, 1)) = 0.75

        [Header(Flow)]
        [NoScaleOffset] _NoiseTex ("Noise (RG slope, B foam)", 2D) = "gray" {}
        _FlowSpeed ("Flow speed (negative = reverse)", Float) = 1.6
        _WaveStrength ("Wave strength", Range(0, 2)) = 0.6
        _Refraction ("Refraction", Range(0, 0.1)) = 0.035

        [Header(Foam)]
        _FoamAmount ("Rapid foam", Range(0, 1)) = 0.35
        _ShoreWidth ("Shore foam depth (m)", Float) = 0.35

        [Header(Light and rain)]
        _Glint ("Glint", Range(0, 8)) = 1.5
        _RainRipples ("Rain ripples", Range(0, 2)) = 0.7
        _Reflect ("Still-water reflection", Range(0, 1)) = 0
        [Toggle] _EdgeMask ("Fade edge by UV2 (puddles only)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor, _DeepColor, _SkyColor, _FoamColor;
                float _DepthRange, _Clarity, _FlowSpeed, _WaveStrength, _Refraction;
                float _FoamAmount, _ShoreWidth, _Glint, _RainRipples;
                float _Reflect, _EdgeMask;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 mask : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fog : TEXCOORD2;
                float2 mask : TEXCOORD3;   // UV2 của vũng nước (-1..1), chỉ dùng khi bật _EdgeMask
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv * 4.0; // mesh lưu uv = mét / 4, đổi về mét
                o.mask = input.mask;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv).rgb; }

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Vòng tròn mưa loang ra: mỗi ô lưới một giọt, lệch pha ngẫu nhiên. Trả về độ dốc (xy) và độ sáng viền (z).
            float3 RainRing(float2 p, float time)
            {
                float2 cell = floor(p), local = frac(p);
                float2 rnd = Hash2(cell);
                float phase = frac(time * 1.4 + rnd.x);
                float2 d = local - (0.3 + 0.4 * Hash2(cell + floor(time * 1.4 + rnd.x) * 17.0));
                float len = length(d);
                float ring = saturate(1.0 - abs(len - phase * 0.3) / 0.035) * (1.0 - phase) * (1.0 - phase);
                return float3(d / max(len, 1e-4) * ring, ring);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float time = _Time.y;
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float surfaceEye = -TransformWorldToView(i.positionWS).z;
                float depth = max(0.0, LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - surfaceEye);

                // Các lớp trôi khác tốc độ và lệch ngang khác nhau, thêm méo chậm, để vân tự đổi hình thay vì đi thành hàng.
                float2 uv = i.uv;
                uv.x += sin(uv.y * 0.55) * 0.25; // dòng uốn nhẹ
                float bank = saturate(depth / max(_DepthRange, 0.01));
                float travel = time * _FlowSpeed;
                uv.y += (Noise(float2(uv.x * 0.21, 0.5)).b - 0.5) * 2.2; // so le theo chiều ngang (không đổi theo thời gian nên không bị kéo giãn)
                uv += (Noise(float2(uv.x * 0.17, (uv.y - travel * 0.35) * 0.07)).rg - 0.5) * float2(0.6, 1.2);

                // Ba lớp sóng trôi xuôi (+V) với tỉ lệ và tốc độ khác nhau.
                float3 n1 = Noise(float2(uv.x * 0.45 + time * 0.022, (uv.y - travel) * 0.11));
                float3 n2 = Noise(float2(uv.x * 0.9 + 0.37 - time * 0.041, (uv.y - travel * 1.35) * 0.24) + (n1.rg - 0.5) * 0.12);
                float3 n3 = Noise(float2(uv.x * 1.1 - 0.21 + time * 0.06, (uv.y - travel * 0.65) * 0.8));
                float2 slope = ((n1.rg - 0.5) * 0.9 + (n2.rg - 0.5) * 0.8 + (n3.rg - 0.5) * 0.45) * _WaveStrength;

                float3 ring = RainRing(i.positionWS.xz * 1.7, time) + RainRing(i.positionWS.xz * 2.3 + 11.3, time + 0.37);
                ring *= _RainRipples;
                slope += ring.xy * 0.6;

                float3 normalWS = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // Khúc xạ đáy suối; bỏ lệch nếu mẫu lệch rơi vào vật đứng trên mặt nước (đá, chân nhân vật).
                float2 refractUV = screenUV + slope * _Refraction * saturate(depth * 2.0);
                float refractDepth = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams) - surfaceEye;
                if (refractDepth < 0.0) { refractUV = screenUV; refractDepth = depth; }
                float3 bed = SampleSceneColor(refractUV);

                float deep = saturate(refractDepth / max(_DepthRange, 0.01));
                float3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                float3 color = lerp(bed * lerp(1.0, 0.55, deep), water, saturate(lerp(1.0 - _Clarity, 0.92, deep)));

                // Phản chiếu trời giả: sóng nghiêng làm sáng tối thay đổi theo dòng chảy.
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), 3.0);
                float shimmer = smoothstep(-0.1, 0.7, slope.y + slope.x * 0.5);
                color = lerp(color, _SkyColor.rgb, saturate(fresnel * 1.2 + shimmer * 0.16 + _Reflect * (0.55 + 0.9 * n1.b * n2.b)));

                // Bọt: vệt dài giữa dòng, và viền quanh bờ / đá (chỗ nước nông).
                float streak = Noise(float2(uv.x * 0.8 + (n1.r - 0.5) * 0.2, (uv.y - travel * 1.2) * 0.08)).b;
                float speck = Noise(float2(uv.x * 1.7 - time * 0.09, (uv.y - travel * 0.7) * 0.4) + (n2.rg - 0.5) * 0.1).b;
                float rapid = smoothstep(1.0 - _FoamAmount * 0.6, 1.35 - _FoamAmount * 0.4, streak * 0.65 + speck * 0.55);
                float shore = 1.0 - saturate(depth / max(_ShoreWidth, 0.01));
                float lap = smoothstep(0.35, 0.75, speck + shore * 0.6 + sin(depth * 22.0 - time * 3.5) * 0.12);
                float foam = saturate(rapid * lerp(0.55, 1.0, bank) + shore * lap);

                // Ánh đèn: trăng / đèn chính và các đèn điểm (ma trơi) lấp lánh trên sóng.
                Light mainLight = GetMainLight();
                float3 glint = mainLight.color * pow(saturate(dot(normalWS, normalize(mainLight.direction + viewDir))), 90.0);
                float3 foamLight = 0.55 + mainLight.color * 0.25;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS);
                    float3 radiance = light.color * light.distanceAttenuation;
                    glint += radiance * pow(saturate(dot(normalWS, normalize(light.direction + viewDir))), 40.0);
                    color += radiance * water * 0.35;
                    foamLight += radiance * 0.2;
                LIGHT_LOOP_END
                #endif

                color += glint * _Glint;
                color = lerp(color, _FoamColor.rgb * foamLight, foam * _FoamColor.a * 0.8);
                color += _FoamColor.rgb * ring.z * 0.2;

                color = MixFog(color, i.fog);
                // Mesh suối không có UV2 (Unity có thể lấy UV0 thế vào) nên chỉ đọc mask khi material bật _EdgeMask.
                float edge = _EdgeMask > 0.5 ? saturate((1.0 - length(i.mask)) * 5.0) : 1.0;
                return float4(color, saturate(depth * 12.0) * edge); // mép nước tan dần vào bờ
            }
            ENDHLSL
        }
    }
}
