Shader "Shampoo Fairy/Slime"
{
    Properties
    {
        _Levels ("Patch depth", 2D) = "black" {}
        _MapScale ("Inverse map size", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Levels);
            SAMPLER(sampler_Levels);
            CBUFFER_START(UnityPerMaterial)
                float4 _MapScale;
            CBUFFER_END

            struct Surface
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 detail : TEXCOORD3;
            };

            Surface Vert(float3 p : POSITION, float3 n : NORMAL, float2 detail : TEXCOORD0)
            {
                Surface o;
                float t = _Time.y;
                o.uv = p.xz * _MapScale.xy + .5;
                // Continuous across patch and chunk seams. The footprint stays fixed
                // while trapped gas expands and recedes above the liquid.
                float2 warp = .051 * sin(p.zx * 6.7 + sin(p.xz * 3.3))
                            + .018 * sin(p.zx * 15.5 + p.xz * 4.9);
                float pulse = sin(t * (1.2 + detail.y) + detail.y * 19);
                p.y += max(p.y - .068, 0) * (-.25 + .19 * pulse);
                p.y += saturate(p.y * 14.7) * .004 * sin(dot(p.xz, float2(6,4)) + t);
                p.xz += warp;
                o.world = TransformObjectToWorld(p);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.detail = float2(detail.x, detail.x < 0 ? detail.y : pulse);
                return o;
            }

            // The manor uses a flat ambient colour without a skybox. Use broad
            // reflected ceiling light and narrow, broken window reflections.
            float Window(float3 r)
            {
                float2 pane = abs(float2(dot(r.xz, float2(-.34,.94)), r.y - .38));
                float frame = 1 - smoothstep(.19,.27,pane.x);
                frame *= (.55 + .45 * smoothstep(.004,.024,pane.x));
                return frame * smoothstep(.07,.27,r.y) * (1 - smoothstep(.51,.65,r.y))
                    * (.35 + .65 * smoothstep(.012,.045,pane.y));
            }

            // Tiny pockets suspended below the surface move more slowly than
            // the sheen. Fade them before they become subpixel highlights.
            float Inclusions(float2 p, float2 view)
            {
                float2 q = (p + view * .016) * 9;
                float3 h = frac(floor(q).xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                h = frac((h.xxy + h.yzz) * h.zyx);
                float2 d = frac(q) - .5 + .55 * (h.xy - .5);
                float radius = .034 + .13 * h.z * h.z;
                float ring = length(d) / radius;
                float light = smoothstep(.45,1,ring) * (1 - smoothstep(1,1.38,ring));
                return light * (.49 + .51 * saturate(dot(d, float2(7,7)))) - .47 * (1 - smoothstep(.3,.91,ring));
            }

            half4 Frag(Surface i) : SV_Target
            {
                if (i.detail.x < 0) return half4(.046,.012,.052, i.detail.y * i.detail.y);

                float3 view = normalize(GetWorldSpaceViewDir(i.world));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float bubble = saturate(i.detail.x);
                float height = saturate(i.world.y / (i.detail.x > 1.5 ? .019 : .068));
                float2 p = i.world.xz;
                float t = _Time.y * .48;
                float2 swell = sin(p * 7 + 1.7 * sin(p.yx * 4.2 + t) - t);
                float2 streak = sin(p.yx * 18 + 2.7 * swell + t);
                float2 fine = sin(p * 39 + 1.8 * streak + t);
                float depth = SAMPLE_TEXTURE2D(_Levels, sampler_Levels, i.uv + swell * .046 * _MapScale.xy).r;
                float core = smoothstep(.5, .84, depth);
                float vein = .5 + .5 * sin(dot(p, float2(5,9)) + 2.4*swell.x + swell.y + .55*streak.x + t);
                float3 n = normalize(i.normal);
                float2 ripple = .09 * swell + .045 * streak + .012 * fine;
                n.xz += ripple * (1 - .95 * bubble);
                n.y *= lerp(1, 1.35 - .31 * i.detail.y, bubble);
                n = normalize(n);
                float3 reflected = reflect(-view, n);
                float facing = saturate(dot(n,view));
                float fresnel = pow(1 - facing, 3);
                float sunlit = sun.shadowAttenuation;
                float diffuse = saturate(dot(n, sun.direction)) * sunlit;

                // Deep pools absorb more light. The thinner meniscus transmits a
                // violet band just above its dark contact line.
                float3 pigment = lerp(float3(.34,.068,.61), float3(.043,.003,.12), core);
                pigment *= .79 + .26 * vein + .14 * swell.x;
                pigment += float3(.096,.005,.066) * (vein*vein) * (1 - .65 * core);
                float3 col = pigment * (.49 + .73 * diffuse);
                float nearMask = 1 - smoothstep(1.8, 4.8, distance(i.world, GetCameraPositionWS()));
                col += float3(.086,.031,.123) * Inclusions(p + .012*swell,view.xz) * nearMask * (1 - bubble)
                    * smoothstep(.42,.91, height) * smoothstep(-.96,.28,streak.x);
                col += float3(.24,.011,.18) * (1 - n.y) * (.5 + .5 * vein);
                col *= .09 + .91 * smoothstep(.09,.87,height);
                col = lerp(col, col * (.18 + .7 * n.y) + float3(.088,.006,.13) * n.y, bubble);

                float shine = smoothstep(.19,.90,height) * (.55 + .45 * sunlit);
                float sky = smoothstep(-.08,.8,reflected.y);
                col += float3(.36,.4,.70) * (fresnel * (.2+.8*sky) + .068 * sky) * shine;
                col += float3(.84,.88,1) * Window(reflected) * (.045 + .46*fresnel + .51*bubble) * shine;
                float softbox = saturate(dot(reflected, float3(-.68,.64,.36)));
                col += float3(.85,.85,1) * pow(softbox,72) * (.12 + .88*bubble) * shine;
                float light = saturate(dot(reflected, sun.direction));
                col += sun.color * (pow(light,30)*.19 + pow(light,230)*1.4) * shine;
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
