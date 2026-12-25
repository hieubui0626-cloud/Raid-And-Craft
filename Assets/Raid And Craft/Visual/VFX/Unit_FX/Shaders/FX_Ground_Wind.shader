// Gió là là mặt đất, dùng làm dấu hiệu báo đòn: sương mỏng bị kéo thành thớ theo dòng chảy, dày mỏng không đều, mép tan dần.
// Lưới vẽ rộng hơn vùng nguy hiểm _Pad lần để mép có chỗ tan; mép thật nằm ở nửa độ đậm.
Shader "RAC/FX/Ground_Wind"
{
    Properties
    {
        [Enum(Swirl_In,0,Gust_Out,1,Stream,2,Pull_In,3)] _Style ("Style", Float) = 0
        _Shape ("Shape", Float) = 0
        _Color ("Color", Color) = (0.5, 0.62, 0.76, 1)
        _Progress ("Progress", Float) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Half_Angle ("Half Angle (Sector)", Float) = 55
        _Aspect ("Length / Width (Lane)", Float) = 4
        _Pad ("Mesh Padding", Float) = 1.3
        _Radius ("Radius / Half Width (m)", Float) = 1.5
        _Strength ("Strength", Range(0, 3)) = 1
        _Cover ("Cover (0 = light only)", Range(0, 1)) = 0.6
        _Speed ("Speed", Float) = 1
        _Edge_Soft ("Edge Softness", Range(0.05, 0.8)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-19" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            Name "Wind"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Style, _Shape, _Progress, _Alpha, _Half_Angle, _Aspect, _Pad, _Radius, _Strength, _Cover, _Speed, _Edge_Soft;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = i.uv;
                o.world = w.xz;
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            // Nhiễu lặp lại theo x sau "period" ô (để cuốn quanh vòng tròn không lộ đường nối). period lớn = coi như không lặp.
            float Noise(float2 p, float period)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float x0 = c.x - period * floor(c.x / period), x1 = c.x + 1 - period * floor((c.x + 1) / period);
                return lerp(lerp(Hash(float2(x0, c.y)), Hash(float2(x1, c.y)), f.x), lerp(Hash(float2(x0, c.y + 1)), Hash(float2(x1, c.y + 1)), f.x), f.y);
            }
            float Fbm(float2 p, float period)
            {
                float v = Noise(p, period) * 0.5;
                v += Noise(p * 2 + 13, period * 2) * 0.27;
                v += Noise(p * 4 + 29, period * 4) * 0.15;
                v += Noise(p * 8 + 47, period * 8) * 0.08;
                return v;
            }
            // Thớ gió. across: ngang dòng (số thớ), along: dọc dòng (m), chảy theo chiều along tăng.
            // period phải CHẴN (có lớp dùng nửa chu kỳ). Hai lớp trôi khác tốc độ, uốn nhẹ, nên không lặp thành vạch đều.
            float Wisps(float across, float along, float flow, float period)
            {
                float bend = (Noise(float2(across * 0.5, along * 0.8 - flow * 0.5), max(1, period * 0.5)) - 0.5) * 1.3;
                float a = Fbm(float2(across + bend, along * 0.55 - flow), period);
                float b = Fbm(float2(across * 2 + bend * 1.6 + 5, along * 0.9 - flow * 1.6), period * 2);
                float patch = Noise(float2(across * 0.5 + 3, along * 0.45 - flow * 0.7), max(1, period * 0.5));
                float body = smoothstep(0.42, 0.95, a) * 0.95 + smoothstep(0.5, 0.95, b) * 0.6;
                return body * lerp(0.4, 1, smoothstep(0.15, 0.7, patch)) + a * a * 0.42; // phần sau: lớp sương mỏng phủ đều, giữ hình vùng
            }
            half4 frag(Varyings i) : SV_Target
            {
                float P = _Progress, t = _Time.y * _Speed, m = 0;
                float ragged = Fbm(i.world * 1.4 + t * 0.15, 4096) - 0.5;      // mép lồi lõm tự nhiên
                float soft = _Edge_Soft;
                const float FREE = 4096;

                if (_Style > 1.5 && _Style < 2.5)
                {
                    float x = i.uv.x * _Pad, len = _Aspect * _Radius * 2, s = i.uv.y * len;   // m
                    float edge = 1 - smoothstep(1 - soft, 1 + soft * 0.6, abs(x) + ragged * 0.5);
                    float ext = _Radius * (_Pad - 1) * 2 + 0.25;
                    float ends = smoothstep(0, ext * 2, s + ragged * 0.6) * smoothstep(0, ext * 2, len - s + ragged * 0.6);
                    float reach = 1 - smoothstep(P - 0.28, P + 0.02, i.uv.y + ragged * 0.12);
                    m = Wisps(x * _Radius * 3.2 + 40, s * 0.75, t * 1.5, FREE) * edge * ends * reach * 1.15;
                }
                else
                {
                    float2 p = i.uv * _Pad;
                    float r = length(p), a = atan2(p.x, p.y), m_r = r * _Radius;
                    float turn = a / 6.28318;
                    float edge = 1 - smoothstep(1 - soft, 1 + soft * 0.6, r + ragged * 0.4);
                    if (_Style < 0.5)
                    {
                        // Xoáy: thớ sương quấn theo đường xoắn, cả vòng siết dần về tâm.
                        float k = saturate(P), R = lerp(1.05, 0.12, k * k * (3 - 2 * k));
                        float q = r / R;
                        float spiral = turn + log(q + 0.2) * 0.42 + t * 0.32;
                        float w = Wisps(spiral * 6, -log(q + 0.25) * 1.4, t * 0.8, 6);
                        float body = w * (1 - smoothstep(0.55, 1.25, q + ragged * 0.5)) * smoothstep(0, 0.22, q);
                        // Phần đã siết qua: còn hơi mỏng bị hút theo, đủ để thấy vùng ban đầu.
                        float trail = Wisps((turn + r * 0.35 + t * 0.12) * 10, -m_r * 0.8, t * 1.1, 10) * 0.55 * edge * smoothstep(R * 0.5, R * 1.1, r);
                        m = (body * (0.9 + 0.5 * k) + trail) * 1.5;
                    }
                    else if (_Style < 1.5)
                    {
                        // Cơn gió toả chậm ra theo quạt, đầu gió dày hơn rồi loãng.
                        float u = a / radians(max(1, _Half_Angle));
                        float side = 1 - smoothstep(1 - soft * 1.1, 1 + soft * 0.35, abs(u) + ragged * 0.45);
                        float w = Wisps((a + r * 0.22 + ragged * 0.25) * 5.5 + 40, m_r * 0.7, t * 0.8, FREE);
                        float reach = 1 - smoothstep(P - 0.32, P + 0.05, r + ragged * 0.25);
                        float front = smoothstep(P - 0.6, P - 0.12, r);
                        m = w * side * edge * reach * (0.65 + 0.7 * front) * smoothstep(0.08, 0.6, r) * 1.8;
                    }
                    else
                    {
                        // Dồn lực: sương bị hút về tâm, dày và nhanh dần.
                        float k = saturate(P), flow = t * 0.8 + k * k * 1.6;
                        float w = Wisps((turn + r * 0.05) * 18, -m_r * 0.62, flow, 18);
                        m = w * edge * smoothstep(0.02, 0.35, r) * lerp(0.35, 0.85, k);
                    }
                }
                m = 1 - exp(-max(0, m) * _Strength);
                m *= _Alpha;
                return half4(_Color.rgb * m, m * _Cover);
            }
            ENDHLSL
        }
    }
}
