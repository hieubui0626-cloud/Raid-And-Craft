// Vết nứt để lại trên đường tia quét: khe tối chạy ngoằn ngoèo, nhánh nứt hai bên, đất cháy sém. Chỗ vừa quét còn ánh lên rồi nguội dần.
// Dùng với Ground_Telegraph dạng Lane: _Progress là đầu vết đang mở, vượt quá 1 thì cả vết nguội tiếp.
Shader "RAC/FX/Ground_Crack"
{
    Properties
    {
        _Shape ("Shape (Lane)", Float) = 1
        _Color ("Heat Color", Color) = (0.2, 0.42, 0.16, 0.9)
        _Progress ("Progress", Float) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Half_Angle ("Unused", Float) = 0
        _Aspect ("Length / Width", Float) = 5
        _Cooling ("Cooling", Float) = 3.5
        _Heat ("Heat", Float) = 1.2
        [Toggle] _Network ("Network (whole area)", Float) = 0
        _Scale ("Network Scale", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-21" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            Name "Crack"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape, _Progress, _Alpha, _Half_Angle, _Aspect, _Cooling, _Heat, _Network, _Scale;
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
            float2 Hash2(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(c).x, Hash2(c + float2(1, 0)).x, f.x), lerp(Hash2(c + float2(0, 1)).x, Hash2(c + 1).x, f.x), f.y);
            }
            // Khoảng cách tới cạnh ô Voronoi = các mảng đất vỡ.
            float Plates(float2 p)
            {
                float2 c = floor(p), f = frac(p), best = 0;
                float d = 8;
                int x, y;
                for (y = -1; y <= 1; y++) for (x = -1; x <= 1; x++)
                {
                    float2 r = float2(x, y) + Hash2(c + float2(x, y)) - f;
                    if (dot(r, r) < d) { d = dot(r, r); best = r; }
                }
                float e = 8;
                for (y = -2; y <= 2; y++) for (x = -2; x <= 2; x++)
                {
                    float2 r = float2(x, y) + Hash2(c + float2(x, y)) - f;
                    if (dot(r - best, r - best) > 0.0001) e = min(e, dot(0.5 * (best + r), normalize(r - best)));
                }
                return e;
            }
            // Cả vùng nứt vỡ, mở dần từ gốc làn / tâm vòng tròn. Mép khe bắt sáng nhẹ để thấy được trong map tối.
            half4 Network(Varyings i)
            {
                bool lane = _Shape > 0.5 && _Shape < 1.5;
                float r = length(i.uv), along = lane ? i.uv.y : r;
                float side = lane ? abs(i.uv.x) : r;
                float ragged = Noise(i.world * 2.3) * 0.6 + Noise(i.world * 6) * 0.4;
                // Càng ra mép khe càng hẹp rồi mất hẳn, không cắt thành đường.
                float area = 1 - smoothstep(0.5, 1.0, side + (ragged - 0.5) * 0.45);
                if (lane) area *= smoothstep(0, 0.08, i.uv.y + (ragged - 0.5) * 0.05) * smoothstep(1, 0.9, i.uv.y + (ragged - 0.5) * 0.08);
                float opened = saturate((_Progress * 1.2 - along - (ragged - 0.5) * 0.3) * 4);
                float grow = opened * saturate(area * 1.7);
                float2 q = i.world * _Scale + (float2(Noise(i.world * 5), Noise(i.world * 5 + 17)) - 0.5) * 0.12 + (float2(Noise(i.world * 17), Noise(i.world * 17 + 9)) - 0.5) * 0.07;
                float d1 = Plates(q), d2 = Plates(q * 2.1 + 5);
                float w1 = (0.012 + 0.04 * Noise(i.world * 1.7)) * grow, w2 = 0.028 * grow * step(0.45, Noise(i.world * 0.9 + 3));
                float gap = max(1 - smoothstep(w1 * 0.7, w1 + 0.012, d1), (1 - smoothstep(w2 * 0.6, w2 + 0.015, d2)) * 0.7) * step(0.02, grow);
                // Mép khe bắt sáng một phía, chỗ có chỗ không, như gờ đất nhô lên.
                float lit = saturate((Plates(q + float2(0.05, 0.035)) - d1) * 26);
                float rim = lit * (1 - smoothstep(w1 + 0.01, w1 + 0.05, d1)) * (1 - gap) * smoothstep(0.3, 0.7, Noise(i.world * 4.3 + 7));
                float dust = (0.1 + 0.3 * ragged * ragged) * saturate(area * 1.3);
                float a = saturate(gap * 0.92 * smoothstep(0, 0.3, area) + dust) * saturate(opened) * _Alpha * _Color.a;
                return half4(float3(0.008, 0.009, 0.012) * a + _Color.rgb * rim * grow * _Alpha * _Heat, a);
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (_Network > 0.5) return Network(i);
                float x = i.uv.x, s = i.uv.y * _Aspect * 2; // cùng đơn vị nửa bề rộng
                float wander = (Noise(float2(s * 0.7, 5.3)) - 0.5) * 0.55 + (Noise(float2(s * 3.1, 9.1)) - 0.5) * 0.28;
                float ends = smoothstep(0, 0.6, s) * smoothstep(0, 0.9, _Aspect * 2 - s);
                float reveal = 1 - smoothstep(_Progress - 0.015, _Progress, i.uv.y);

                float off = abs(x - wander), grain = Noise(i.world * 9);
                float gap = (0.05 + 0.11 * Noise(float2(s * 2.3, 1.7))) * ends;
                float main = 1 - smoothstep(gap * 0.6, gap + 0.03, off);
                float near = saturate(1 - off / (0.45 + 0.45 * Noise(float2(s * 1.7, 21))));
                float branch = (1 - smoothstep(0.015, 0.02 + 0.09 * near, Plates(i.world * 2.4))) * near * ends;
                float crack = saturate(max(main, branch));
                float scorch = near * near * ends * (0.35 + 0.5 * grain);

                float age = max(0, _Progress - i.uv.y);
                float heat = exp(-age * _Cooling) * _Heat;
                float alpha = saturate(crack * 0.9 + scorch * 0.55) * reveal * _Alpha * _Color.a;
                float3 dark = float3(0.012, 0.014, 0.012);
                float3 glow = _Color.rgb * heat * (crack * 0.9 + scorch * 0.35) * reveal * _Alpha;
                return half4(dark * alpha + glow, alpha);
            }
            ENDHLSL
        }
    }
}
