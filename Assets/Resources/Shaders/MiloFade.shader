// ★ NEW FILE: every line below is new.
// MiloFade: a see-through two-tone toon look for Milo while he stands in the camera's way.
// MiloFollow swaps his toon materials to copies of this one while faded, and back after.
// It has no ShadowCaster pass, so he casts no shadow while faded.
// Lives in a Resources folder so it is always included in builds (MiloFollow finds it by name).
Shader "Homebound/MiloFade"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _ShadeColor("Shade Color", Color) = (0.7, 0.7, 0.7, 1)
        _ShadeStep("Shade Step", Range(0, 1)) = 0.55
        _BaseMap("Base Map", 2D) = "white" {}
        _Alpha("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _ShadeColor;
            float4 _BaseMap_ST;
            float _ShadeStep;
            float _Alpha;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS   : TEXCOORD0;
            float2 uv         : TEXCOORD1;
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            return o;
        }
        ENDHLSL

        // Depth first, so only his front surface shows (no see-through legs behind his body).
        Pass
        {
            Name "FadeDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            half4 fragDepth(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        // Colour: lit side = base colour, dark side = shade colour, like the toon shader's first shade step.
        Pass
        {
            Name "FadeColor"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag(Varyings i) : SV_Target
            {
                Light mainLight = GetMainLight();
                float3 n = normalize(i.normalWS);
                float halfLambert = dot(n, mainLight.direction) * 0.5 + 0.5;
                float lit = smoothstep(_ShadeStep - 0.01, _ShadeStep + 0.01, halfLambert);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 col = lerp(_ShadeColor.rgb, _BaseColor.rgb, lit) * tex.rgb;
                col *= saturate(mainLight.color);
                return half4(col, _Alpha * tex.a);
            }
            ENDHLSL
        }
    }
}
