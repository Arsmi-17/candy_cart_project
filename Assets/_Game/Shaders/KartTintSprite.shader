// The in-game kart: a SpriteRenderer whose frames carry their tint mask as the secondary
// texture _MaskTex (Tools/kart3d -> finish_sprite.py -> KartFxBuilder). Unlit, like the rest of
// the game's sprites. Colours are set per renderer by KartLook through a property block.
Shader "Candy Kart/Kart Tint (Sprite)"
{
    Properties
    {
        _MainTex ("Detail", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Tint Mask (secondary texture)", 2D) = "black" {}
        _KartColor ("Kart Body", Color) = (1, 0.302, 0.553, 1)
        _HelmetColor ("Helmet", Color) = (0.263, 0.851, 0.678, 1)
        _ShadowTint ("Shadow Tint (lilac)", Color) = (0.647, 0.573, 1, 1)
        _Shade ("Shadow Shade", Range(0, 1)) = 0.7
        _ShadowMix ("Shadow Tint Mix", Range(0, 1)) = 0.18
        _Highlight ("Highlight", Range(0, 1)) = 0.3

        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        // Premultiplied: CK_KartTint adds the two passes' coverage together.
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
        #include "KartTint.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float4 color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_SKINNED_VERTEX_INPUTS
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4  color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_MaskTex);
        SAMPLER(sampler_MaskTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _KartColor;
            half4 _HelmetColor;
            half4 _ShadowTint;
            half _Shade;
            half _ShadowMix;
            half _Highlight;
        CBUFFER_END

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            UNITY_SKINNED_VERTEX_COMPUTE(v);
            SetUpSpriteInstanceProperties();
            v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
            o.positionCS = TransformObjectToHClip(v.positionOS);
            o.uv = v.uv;
            o.color = v.color * _Color * unity_SpriteColor;
            return o;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float4 detail = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            float4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv);
            float4 c = CK_KartTint(detail, mask, _KartColor.rgb, _HelmetColor.rgb, _ShadowTint.rgb,
                                   _Shade, _ShadowMix, _Highlight);
            // Renderer colour (fades, the crash flash): straight colour times, coverage times.
            c.rgb *= i.color.rgb * i.color.a;
            c.a *= i.color.a;
            return c;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }
    }
}
