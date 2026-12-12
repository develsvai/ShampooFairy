Shader "Shampoo Fairy/Liquid"
{
    Properties
    {
        _Tint ("Liquid colour", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            struct Surface
            {
                float4 clipPos : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            Surface Vert(float3 p : POSITION)
            {
                Surface o;
                o.clipPos = TransformObjectToHClip(p);
                o.normal = TransformWorldToViewDir(TransformObjectToWorldNormal(p));
                return o;
            }

            half4 Frag(Surface i) : SV_Target
            {
                // A bright rim and two reflections keep small drops readable against ink.
                float3 n = normalize(i.normal);
                half3 colour = lerp(half3(.25,.58,.87), _Tint.rgb, saturate(.68 + .49*n.y - .14*n.x));
                float spot = 1 - smoothstep(.10, .17, distance(n.xy, float2(-.36,.49)));
                spot += 1 - smoothstep(.035, .085, distance(n.xy, float2(-.12,.63)));
                float rim = 1 - smoothstep(.1,.52,n.z);
                return half4(lerp(colour, 1, saturate(spot + rim * .93)), 1);
            }
            ENDHLSL
        }
    }
}
