// Hiệu ứng vũ khí vẽ bằng toán (không cần texture), cộng sáng. Màu và độ mờ lấy từ Vertex Color.
//   Dash_Ring  vòng tròn đứt nét (gió, vũ khí tầm xa vật lý)
//   Burst      chớp sáng nhiều tia dài ngắn khác nhau (phép)
//   Halo       đĩa mờ có viền sáng (phép)
//   Trail      vệt chém: U = 0 mới -> 1 cũ, V = 0 gốc lưỡi -> 1 mũi lưỡi
Shader "RAC/FX/Weapon_Additive"
{
    Properties
    {
        [Enum(Dash_Ring,0,Burst,1,Halo,2,Trail,3)] _Shape ("Shape", Float) = 0
        _Intensity ("Intensity", Float) = 2
        _Radius ("Radius", Range(0.05, 1)) = 0.8
        _Width ("Width", Range(0.005, 0.5)) = 0.06
        _Count ("Count (dashes / rays / streaks)", Float) = 60
        _Fill ("Fill", Range(0, 1)) = 0.6
        _Drop ("Drop", Range(0, 1)) = 0.2
        _Arcs ("Arcs (Dash Ring)", Float) = 7
        _Seed ("Seed", Float) = 1
        _Pull ("Pull To Camera (m)", Float) = 0.6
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
                float _Radius;
                float _Width;
                float _Count;
                float _Fill;
                float _Drop;
                float _Arcs;
                float _Seed;
                float _Pull;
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

            float Hash(float n) { return frac(sin(n * 12.9898 + _Seed * 78.233) * 43758.5453); }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 view = TransformWorldToView(TransformObjectToWorld(input.positionOS.xyz));
                o.positionCS = TransformWViewToHClip(view);
                // Kéo độ sâu về phía camera để hiệu ứng không bị thân mục tiêu che mất một nửa (kích thước trên màn hình giữ nguyên).
                float4 near = TransformWViewToHClip(float3(view.xy, min(view.z + _Pull, -0.05)));
                o.positionCS.z = near.z / near.w * o.positionCS.w;
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            float DashRing(float2 p)
            {
                float d = length(p);
                float a = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float band = saturate(1.0 - abs(d - _Radius) / _Width);
                band = smoothstep(0.0, 0.7, band);

                float count = max(3.0, round(_Count)), arcs = max(1.0, round(_Arcs));
                float c = a * count;
                float dash = 1.0 - smoothstep(_Fill * 0.5, _Fill * 0.5 + 0.16, abs(frac(c) - 0.5));
                dash *= step(_Drop * 0.6, Hash(floor(c))) * (0.55 + 0.45 * Hash(floor(c) + 31.0));

                float s = a * arcs;
                float gap = smoothstep(0.0, 0.12, abs(frac(s) - 0.5) * -1.0 + 0.5);
                float arc = step(_Drop, Hash(floor(s) + 7.0)) * gap;

                float glow = saturate(1.0 - abs(d - _Radius) / (_Width * 3.0));
                return (band * dash + glow * glow * 0.12) * arc;
            }

            float Burst(float2 p)
            {
                float d = length(p);
                float a = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float count = max(3.0, round(_Count));
                float c = a * count, id = floor(c);
                float centre = 0.5 + (Hash(id) - 0.5) * 0.4;
                float len = lerp(0.35, 1.0, Hash(id + 11.0) * Hash(id + 5.0) + 0.25 * step(0.75, Hash(id + 3.0)));
                float halfWidth = _Fill * 0.5 * lerp(0.45, 1.0, Hash(id + 17.0));
                float ray = 1.0 - smoothstep(halfWidth * 0.35, halfWidth, abs(frac(c) - centre));
                ray *= saturate(1.0 - d / min(len, 1.0));
                float core = pow(saturate(1.0 - d / max(_Radius, 0.05)), 2.2) * 2.0;
                return ray * 1.1 + core;
            }

            float Halo(float2 p)
            {
                float d = length(p);
                float disc = (1.0 - smoothstep(_Radius - 0.02, _Radius + 0.02, d)) * _Fill * (0.45 + 0.55 * d / _Radius);
                float rim = saturate(1.0 - abs(d - _Radius) / _Width);
                return disc + rim * rim;
            }

            float Trail(float2 uv)
            {
                float age = pow(saturate(1.0 - uv.x), 1.6);
                float v = uv.y;
                float body = v * v * 0.55;
                float edge = smoothstep(1.0 - _Width * 2.0, 1.0 - _Width, v) * smoothstep(1.0, 1.0 - _Width * 0.35, v);
                float n = v * _Count, k = floor(n), f = frac(n);
                float streak = lerp(Hash(k), Hash(k + 1.0), f * f * (3.0 - 2.0 * f));
                body *= lerp(1.0, streak * 1.6, _Drop) * smoothstep(1.0, 0.97, v);
                return (body + edge * 1.3) * age;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float mask;
                if (_Shape < 0.5) mask = DashRing(p);
                else if (_Shape < 1.5) mask = Burst(p);
                else if (_Shape < 2.5) mask = Halo(p);
                else mask = Trail(i.uv);

                mask *= i.color.a * _Intensity;
                return half4(i.color.rgb * mask, 0.0);
            }
            ENDHLSL
        }
    }
}
