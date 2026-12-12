Shader "Shampoo Fairy/Lens Foam"
{
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Age;
                float _Remaining;
            CBUFFER_END

            struct Bubble
            {
                float4 clipPos : SV_POSITION;
                float3 local : TEXCOORD0;
                float opacity : TEXCOORD1;
            };

            Bubble Vert(float3 centre : POSITION, float3 corner : TEXCOORD0)
            {
                float seed = corner.z;
                float phase = seed * 18.85;
                float t = _Age * (1.1 + seed);
                // An immediate splash, a brief bounce, then individual bubbles pop.
                float life = smoothstep(0, .46, _Remaining - .53 * seed);
                float swell = 1 + .09 * sin(_Age * 23) * exp(-9 * _Age) + .025 * sin(t + phase);
                float2 drift = float2(sin(t + phase), cos(1.2 * t + phase)) * .011;
                float2 pos = centre.xy + drift + corner.xy * centre.z * swell * life;
                Bubble o;
                o.clipPos = float4(2 * pos * float2(_ScreenParams.y / _ScreenParams.x, _ProjectionParams.x), .5, 1);
                o.local = corner;
                o.opacity = saturate(life * 3);
                return o;
            }

            half4 Frag(Bubble i) : SV_Target
            {
                float2 p = i.local.xy;
                float r = length(p);
                float aa = max(.003, fwidth(r));
                float mask = 1 - smoothstep(1 - aa, 1, r);
                float depth = sqrt(saturate(1 - r * r));
                float light = saturate(.47 + .48 * p.y - .23 * p.x + .23 * depth);
                half3 shade = lerp(half3(.29, .66, .91), half3(.49, .49, .91), i.local.z);
                half3 col = lerp(shade, half3(.81, 1, .98), light);
                // Pearly lower rim, a soft curved reflection, and a pinpoint of light.
                col = lerp(col, half3(.98, .81, 1), smoothstep(.67, .92, r) * saturate(-p.y) * .67);
                col = lerp(col, 1, smoothstep(.89, .99, r) * .86);
                float2 q = float2(p.x * .8 + p.y * .6, p.y * .8 - p.x * .6);
                float arc = length(float2(q.x * .32, q.y - .74 + .65 * q.x * q.x));
                float glint = 1 - smoothstep(.077, .102 + aa, arc);
                glint += 1 - smoothstep(.054, .066 + aa, distance(q, float2(.42, .62)));
                col = lerp(col, 1, saturate(glint));
                return half4(col, mask * i.opacity);
            }
            ENDHLSL
        }
    }
}
