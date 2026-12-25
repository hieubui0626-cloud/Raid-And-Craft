// Viền mảnh mềm quanh vùng nguy hiểm. _Fill > 0 thì tô thêm phần bên trong, lan dần tới lúc đòn chạm.
Shader "RAC/FX/Ground_Telegraph"
{
    Properties
    {
        [Enum(Circle,0,Lane,1,Sector,2)] _Shape ("Shape", Float) = 0
        _Color ("Color", Color) = (0.5, 0.12, 0.08, 0.6)
        _Progress ("Progress", Range(0, 1)) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Half_Angle ("Half Angle (Sector)", Float) = 55
        _Aspect ("Length / Width (Lane)", Float) = 4
        _Edge ("Edge Width", Range(0.01, 0.2)) = 0.045
        _Fill ("Fill (0 = outline only)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            Name "Telegraph"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape, _Progress, _Alpha, _Half_Angle, _Aspect, _Edge, _Fill;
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
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + 1), f.x), f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float grain = Noise(i.world * 5.0) * 0.6 + Noise(i.world * 13.0) * 0.4;
                float d, fill; // d: khoảng cách vào trong tính từ mép (0 = mép, 1 = tâm); fill: 0 ở chỗ tô trước, 1 ở chỗ tô sau cùng
                if (_Shape > 0.5 && _Shape < 1.5)
                {
                    float side = 1 - abs(i.uv.x);
                    float ends = min(i.uv.y, 1 - i.uv.y) * _Aspect * 2;
                    d = min(side, ends);
                    fill = i.uv.y;
                }
                else
                {
                    float r = length(i.uv);
                    d = 1 - r;
                    fill = r;
                    if (_Shape > 1.5)
                    {
                        float a = degrees(abs(atan2(i.uv.x, i.uv.y)));
                        d = min(d, (_Half_Angle - a) * 0.01745 * max(r, 0.05));
                    }
                }
                d += (grain - 0.5) * 0.035 * _Fill;
                clip(d);
                float edge = _Fill > 0.5 ? 1 - smoothstep(_Edge * 0.5, _Edge, d) : smoothstep(0, _Edge * 0.45, d) * (1 - smoothstep(_Edge * 0.45, _Edge, d));
                float inner = 1 - smoothstep(_Progress - 0.06, _Progress, fill);
                float front = inner * smoothstep(_Progress - 0.16, _Progress - 0.03, fill);
                float a = edge * 0.9 + _Fill * (0.10 + inner * 0.30 * (0.65 + 0.7 * grain) + front * 0.25);
                return half4(_Color.rgb * (0.75 + 0.5 * grain), saturate(a) * _Color.a * _Alpha);
            }
            ENDHLSL
        }
    }
}
