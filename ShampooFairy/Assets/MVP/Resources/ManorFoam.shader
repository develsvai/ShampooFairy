Shader "Shampoo Fairy/Lens Foam"
{
    Properties
    {
        _MainTex ("Illustrated shampoo", 2D) = "white" {}
    }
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Age;
                float _Spread;
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // Mesh vertices and IMGUI quads use different coordinate spaces but identical UVs.
            Varyings Vert(float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.uv = uv - .5;
                o.clipPos = float4(o.uv * 2 * float2(1, _ProjectionParams.x), .5, 1);
                return o;
            }

            // Disturb only the advancing front, never the painted contours underneath.
            float2 froth(float2 p)
            {
                return sin(p.yx * float2(23, 27) + sin(p * 17)) * .024
                    + sin(p.yx * 46 + p * 11) * .009;
            }

            float arrival(float2 p)
            {
                p += froth(p);
                float d = length(p - float2(-.43, .16)) - .102;
                d = min(d, length(p - float2( .32,-.13)) - .080);
                d = min(d, length(p - float2( .56, .20)) - .018);
                d = min(d, length(p - float2(-.25,-.25)) + .028);
                d = min(d, length(p - float2( .00, .07)) + .091);
                d = min(d, length(p - float2(-.72,-.15)) + .125);
                d = min(d, length(p - float2( .71,-.30)) + .162);
                return d;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Cover the reticle while preserving the gaps in the outer silhouette.
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 fit = clamp(float2(aspect / 1.7778, 1.7778 / aspect), .82, 1);
                half4 suds = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, .5 + i.uv * fit * .89);
                if (_Spread < .70)
                {
                    float d = _Spread - arrival(i.uv * float2(1.68, 1));
                    float aa = max(.001, fwidth(d));
                    suds.a *= smoothstep(-aa, aa, d);
                    half3 rim = lerp(half3(.085,.20,.40), half3(.36,.94,.95), smoothstep(.003,.006,d));
                    suds.rgb = lerp(rim, suds.rgb, smoothstep(.009,.021,d));
                }
                // A glint moves across iridescent bubbles while the lather is stuck.
                float gleam = saturate(1 - abs(frac(i.uv.x + .42 * i.uv.y - _Age * .48) - .5) * 26);
                suds.rgb += .28 * gleam * gleam * saturate((suds.b - suds.r) * 2);
                return suds;
            }
            ENDHLSL
        }
    }
}
