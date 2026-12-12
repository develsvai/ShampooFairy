Shader "Shampoo Fairy/Hose spray"
{
    Properties
    {
        _Flow ("Flow time", Float) = 0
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
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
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

            half4 Frag(Surface i) : SV_Target
            {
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
                float t = u*u;
                // Compensate for foreshortening close to the first-person camera.
                float travel = log2(1 + 27*t) * .49 - _Flow * 1.22;
                float eddy = noise(float2(x*5.3, travel*2));
                float bend = x + .092*(eddy-.5);
                float roll = noise(float2(bend*17, travel*5 + eddy));
                float streak = noise(float2(bend*41 + roll*1.9, travel*7));
                float fizz = noise(float2(bend*123,travel*29));
                float edge = abs(bend) + (.16*roll + .08*fizz - .12) * (.34+u);
                float frame = floor(frac(_Time.y * (30./64.)) * 64.);
                float2 flowUV = float2(.5 + bend * (.15+.058*u), .82 - .64*u + .065*(roll-.5));
                half4 fall = SAMPLE_TEXTURE2D_LOD(_Cascade, sampler_Cascade, frameUV(frame,flowUV), 0);
                float crest = smoothstep(.60,.98, u + .12*(roll - .5));
                float aeration = smoothstep(.36,.91,fall.r) + .35*crest;
                float rims = smoothstep(.67,.98,edge);
                float broken = smoothstep(.29,.95,streak + fizz*.25 - .06);
                float froth = saturate(.63*aeration + .52*rims + .52*broken*broken + .28*fizz);
                // Distort the view behind the stream with the moving folds in the water.
                float2 offset = float2(roll + .46*streak - .73, eddy - .5);
                half3 refracted = SampleSceneColor(GetNormalizedScreenSpaceUV(i.clipPos) + offset * .045);
                float lit = saturate(.54*roll + .65*streak + .26*eddy - .21);
                half3 water = lerp(half3(.005,.27,.56),half3(.05,.90,.88),lit);
                water = lerp(water, fall.rgb, .25*fall.a);
                half3 colour = lerp(refracted * half3(.24,.96,1), water, .78 + .13*lit);
                colour = lerp(colour, half3(.90,1,1), froth);
                float glint = smoothstep(.79,.95,streak*.65 + .29*fizz + .18*roll);
                colour += half3(.62,.83,1) * glint;
                float alpha = saturate(.86 + .36*froth + .08*fall.a - .28*u + .21*(fizz-.5));
                alpha *= (1-smoothstep(.80,1,edge)) * (1-smoothstep(.90,1,u));
                return half4(colour,alpha);
            }
            ENDHLSL
        }
    }
}
