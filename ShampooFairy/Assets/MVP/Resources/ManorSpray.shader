Shader "Shampoo Fairy/Hose spray"
{
    Properties
    {
        _Flow ("Flow time", Float) = 0
        _Suds ("Shampoo foam", 2D) = "white" {}
        _Cascade ("Waterfall Loop, 8x8", 2D) = "white" {}
        _Splash ("Water Splash, 8x8", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Suds); SAMPLER(sampler_Suds);
            TEXTURE2D(_Cascade); SAMPLER(sampler_Cascade);
            TEXTURE2D(_Splash); SAMPLER(sampler_Splash);
            CBUFFER_START(UnityPerMaterial)
                float _Flow;
            CBUFFER_END

            struct Surface
            {
                float4 clipPos : SV_POSITION;
                float4 uv : TEXCOORD0;
            };

            Surface Vert(float3 positionOS : POSITION, float4 uv : TEXCOORD0)
            {
                Surface o;
                o.clipPos = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 a = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(a), hash(a+float2(1,0)), f.x),
                            lerp(hash(a+float2(0,1)), hash(a+1), f.x), f.y);
            }

            // Vinish's sheets run left to right starting at the top-left cell.
            float2 frameUV(float frame, float2 uv)
            {
                float row = floor(frame / 8);
                return (float2(frame - row * 8, 7 - row) + clamp(uv,.012,.988)) * .125;
            }

            half4 SoapBubble(float2 p)
            {
                float r = length(p);
                half3 col = lerp(half3(.59,.36,1), half3(.04,.92,.84), saturate(p.y + .53));
                col = lerp(col, half3(1,.64,.93), smoothstep(.58,.91,r) * saturate(-p.y * 2));
                col = lerp(col, 1, smoothstep(.78,.91,r));
                float spec = 1 - smoothstep(.15,.22,length((p - float2(-.34,.46)) * float2(.81,1.2)));
                spec += 1 - smoothstep(.055,.13,length(p - float2(.04,.65)));
                return half4(lerp(col,1,spec), (.64 + .36 * saturate(r + spec)) * (1 - smoothstep(.91,1,r)));
            }

            half4 Frag(Surface i) : SV_Target
            {
                if (i.uv.z > 4.5) return SoapBubble(i.uv.xy * 2 - 1);
                if (i.uv.z > 3.5)
                {
                    float2 uv = i.uv.xy;
                    if (i.uv.w < .5) uv.x = 1 - uv.x;
                    half4 lather = SAMPLE_TEXTURE2D(_Suds, sampler_Suds, uv);
                    lather.rgb = lerp(lather.rgb, half3(.52,1,1), .24);
                    return lather;
                }
                if (i.uv.z > 1.5)
                {
                    float frame = floor((i.uv.z - 2) * 33);
                    half4 foam = SAMPLE_TEXTURE2D_LOD(_Splash, sampler_Splash, frameUV(frame,i.uv.xy), 0);
                    float2 q = i.uv.xy * 2 - 1;
                    return half4(lerp(foam.rgb, 1, .53), foam.a * i.uv.w * (1 - smoothstep(.38,1,dot(q,q))));
                }
                if (i.uv.z > .5)
                {
                    float2 p = i.uv.xy * 2 - 1;
                    float r2 = dot(p,p);
                    half3 drop = lerp(half3(.25,.82,1),1,saturate(.44 + .52*p.y + r2*.6));
                    return half4(drop, (1-smoothstep(.4,1,r2)) * i.uv.w);
                }

                float u = i.uv.x;
                float x = i.uv.y;
                float travel = log2(1 + 27 * u * u) * .63 - _Flow * 1.06;
                float wobble = noise(float2(x * 4.1, travel * 2.3)) - .5;
                float bend = x + .105 * wobble + .032 * sin(8 * travel + 4 * x);
                float roll = noise(float2(bend * 8, travel * 3));
                float streak = noise(float2(bend * 18 + roll, travel * 3.4));
                float crest = smoothstep(.67,.97,u + .12 * (roll - .5));

                // Cool shaded belly, saturated aqua sides and a broad mint sunlit ridge.
                float roundness = i.uv.w;
                float light = saturate(1.28 * roundness - .26 * x - .37 + wobble * .31);
                half3 water = lerp(half3(.009,.10,.40), half3(.005,.55,.84), smoothstep(.06,.73,light));
                water = lerp(water, half3(.13,.96,.82), smoothstep(.56,.99,light));
                water += half3(.06,.085,.09) * smoothstep(.56,.60,roll);
                water *= 1 - .23 * smoothstep(.46,.54,1 - light);
                float2 offset = float2(streak - .5, wobble);
                half3 scene = SampleSceneColor(GetNormalizedScreenSpaceUV(i.clipPos) + offset * .025);
                water = lerp(water, scene * half3(.24,.96,1), .12);

                // Long broken highlights follow the flow. Keep the fine spray at the far end.
                float band = abs(bend + .38 + .11 * (roll - .5));
                float shine = (1 - smoothstep(.037,.058,band)) * smoothstep(.32,.56,streak);
                shine += smoothstep(.74,.83,streak) * smoothstep(.52,.67,roll);
                float frame = floor(frac(_Time.y * (30./64.)) * 64.);
                float2 flowUV = float2(.5 + bend * (.15+.058*u), .82 - .64*u + .065*(roll-.5));
                half4 fall = SAMPLE_TEXTURE2D_LOD(_Cascade, sampler_Cascade, frameUV(frame,flowUV), 0);
                float foam = smoothstep(.63,.78,fall.r + .20 * roll) * (.13 + .82 * crest);
                foam += smoothstep(.75,.81,abs(bend) + .24 * wobble) * smoothstep(.48,.65,roll) * .75;
                foam += (1 - smoothstep(.022,.046,abs(bend - .63))) * smoothstep(.25,.50,streak);
                half3 colour = lerp(water, half3(.92,1,1), saturate(foam + shine));
                colour = lerp(half3(.025,.34,.62),colour,smoothstep(.008,.14,abs(roundness)));
                return half4(colour, (.96 - .16 * crest) * (1 - smoothstep(.94,1,u)));
            }
            ENDHLSL
        }
    }
}
