// Khí và ánh sáng mềm cho vũ khí tầm xa, vẽ bằng toán (không cần texture).
//   Mist   cụm sương / luồng gió: nhiễu nhiều lớp, tan dần theo tuổi hạt
//   Mist_Ring  vòng sương liền, dày mỏng không đều (nằm vuông góc với hướng bắn)
//   Streak vệt bay mảnh cho Trail Renderer: đậm ở giữa, tan về hai mép
//   Flash  chớp dịu, loá ngang nhẹ
//   Aura   quầng sáng mỏng, viền tách màu rất nhẹ như quầng quanh đèn
// Particle System phải gửi thêm StableRandom.x và AgePercent (Custom Vertex Streams) vào TEXCOORD0.zw.
Shader "RAC/FX/Weapon_Soft"
{
    Properties
    {
        [Enum(Mist,0,Flash,1,Aura,2,Mist_Ring,3,Streak,4)] _Shape ("Shape", Float) = 0
        _Intensity ("Intensity", Float) = 1
        _Additive ("Additive (0 = che nền như sương, 1 = cộng sáng)", Range(0, 1)) = 0.5
        _Scale ("Noise Scale", Float) = 3
        _Stretch ("Noise Stretch (Mist)", Range(1, 8)) = 1
        _Softness ("Mist Softness", Range(0.1, 1.5)) = 0.8
        _Radius ("Radius (Aura)", Range(0.1, 1)) = 0.78
        _Width ("Width", Range(0.01, 0.6)) = 0.1
        _Flare ("Flare (Flash)", Range(0, 1)) = 0.35
        _Chroma ("Colour Split (Aura)", Range(0, 0.1)) = 0.025
        _Pull ("Pull To Camera (m)", Float) = 0.3
        _SoftDepth ("Soft Depth (m)", Range(0.01, 2)) = 0.35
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

        Blend One OneMinusSrcAlpha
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Intensity;
                float _Additive;
                float _Scale;
                float _Stretch;
                float _Softness;
                float _Radius;
                float _Width;
                float _Flare;
                float _Chroma;
                float _Pull;
                float _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0; // xy = UV, z = ngẫu nhiên cố định của hạt, w = tuổi 0..1
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float eye : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                float3 view = TransformWorldToView(o.world);
                o.positionCS = TransformWViewToHClip(view);
                float z = min(view.z + _Pull, -0.05);
                float4 near = TransformWViewToHClip(float3(view.xy, z));
                o.positionCS.z = near.z / near.w * o.positionCS.w;
                o.eye = -z;
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * Noise(p);
                    p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 7.3;
                    a *= 0.5;
                }
                return v / 0.9375;
            }

            float Mist(float2 p, float seed, float age)
            {
                float2 q = p * _Scale * float2(1.0 / _Stretch, 1.0) + seed * 37.0;
                q += (Fbm(q * 0.7 + 11.0) - 0.5) * 1.4; // xoắn nhẹ như khói
                float n = Fbm(q + float2(-age * 0.8, age * 0.3));
                float2 e = 1.0 - p * p;
                float body = saturate(e.x) * saturate(e.y) * saturate(1.0 - dot(p, p));
                float cut = lerp(0.30, 0.72, age); // càng già càng thủng, tan từng mảng
                return smoothstep(cut - _Softness * 0.35, cut + _Softness * 0.65, n * (0.5 + 0.6 * body) + body * 0.15) * smoothstep(0.0, 0.9, body);
            }

            float MistRing(float2 p, float seed, float age)
            {
                float d = length(p);
                float2 dir = p / max(d, 0.001);
                // Nhiễu theo vòng tròn (không có đường nối), kéo dài theo tiếp tuyến như sương bị cuốn.
                float n = Fbm(dir * _Scale + float2(seed * 31.0, d * 5.0 - age * 1.5));
                float fine = Fbm(dir * _Scale * 3.0 + float2(d * 9.0, seed * 17.0));
                float x = (d - _Radius - (n - 0.5) * 0.10) / (_Width * (0.7 + 0.9 * n));
                float band = exp(-x * x * (x > 0.0 ? 1.6 : 0.8));
                float thin = smoothstep(lerp(0.05, 0.45, age), lerp(0.55, 0.95, age), n * 0.75 + fine * 0.45);
                return band * thin * smoothstep(1.0, 0.92, d);
            }

            float Flash(float2 p)
            {
                float d = length(p);
                float edge = smoothstep(1.0, 0.35, d);
                float core = exp(-d * d * 26.0) * 1.1;
                float glow = exp(-d * d * 5.0) * 0.32;
                float flare = exp(-abs(p.y) * 26.0) * exp(-p.x * p.x * 5.5) * _Flare;
                return (core + glow + flare) * edge;
            }

            float Ring(float d, float radius)
            {
                float x = (d - radius) / _Width;
                return exp(-x * x * (x > 0.0 ? 9.0 : 3.0)); // mép ngoài gọn, mép trong nhoè vào
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy * 2.0 - 1.0;
                float3 rgb = i.color.rgb;
                float mask;

                if (_Shape < 0.5) mask = Mist(p, i.uv.z, i.uv.w);
                else if (_Shape < 1.5) mask = Flash(p);
                else if (_Shape > 3.5)
                {
                    float v = saturate(1.0 - abs(p.y));
                    float n = Fbm(float2(i.uv.x * _Scale, p.y * 1.5));
                    mask = v * v * lerp(1.0, smoothstep(0.2, 0.7, n), _Softness * 0.6);
                }
                else if (_Shape > 2.5)
                {
                    // Nhìn gần như ngang mặt vòng: mờ đi, không thì lộ ra một nét thẳng mỏng.
                    float3 n = normalize(cross(ddx(i.world), ddy(i.world)));
                    float facing = abs(dot(n, normalize(GetCameraPositionWS() - i.world)));
                    mask = MistRing(p, i.uv.z, i.uv.w) * smoothstep(0.10, 0.40, facing);
                }
                else
                {
                    float d = length(p);
                    float a = atan2(p.y, p.x);
                    float3 rings = float3(Ring(d, _Radius + _Chroma), Ring(d, _Radius), Ring(d, _Radius - _Chroma));
                    // Đậm nhạt không đều quanh vòng, có chỗ gần như mất hẳn.
                    float uneven = 0.35 + 0.65 * smoothstep(0.25, 0.75, Noise(float2(cos(a), sin(a)) * 1.3 + i.uv.z * 19.0 + 5.0));
                    rgb *= rings * uneven;
                    mask = 1.0;
                }

                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                mask *= saturate((scene - i.eye) / _SoftDepth);

                mask *= i.color.a * _Intensity;
                float cover = abs(_Shape - 2.0) < 0.5 ? 0.0 : saturate(mask) * (1.0 - _Additive);
                return half4(rgb * mask, cover);
            }
            ENDHLSL
        }
    }
}
