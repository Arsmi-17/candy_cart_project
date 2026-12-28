// The kart on screens (menu and game-over heroes, shop cards): a UI Image whose sprite is the
// detail pass. UI graphics cannot see a sprite's secondary textures, so KartLookImage copies the
// current frame's _MaskTex onto its own material instance. Stencil and RectMask2D clipping match
// UI/Default, so it works inside scroll views and masks.
Shader "Candy Kart/Kart Tint (UI)"
{
    Properties
    {
        [PerRendererData] _MainTex ("Detail", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Tint Mask", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _KartColor ("Kart Body", Color) = (1, 0.302, 0.553, 1)
        _HelmetColor ("Helmet", Color) = (0.263, 0.851, 0.678, 1)
        _ShadowTint ("Shadow Tint (lilac)", Color) = (0.647, 0.573, 1, 1)
        _Shade ("Shadow Shade", Range(0, 1)) = 0.7
        _ShadowMix ("Shadow Tint Mix", Range(0, 1)) = 0.18
        _Highlight ("Highlight", Range(0, 1)) = 0.3

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent"
            "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "KartTint.hlsl"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            fixed4 _Color;
            fixed4 _KartColor;
            fixed4 _HelmetColor;
            fixed4 _ShadowTint;
            half _Shade;
            half _ShadowMix;
            half _Highlight;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 c = CK_KartTint(tex2D(_MainTex, i.texcoord), tex2D(_MaskTex, i.texcoord),
                                       _KartColor.rgb, _HelmetColor.rgb, _ShadowTint.rgb,
                                       _Shade, _ShadowMix, _Highlight);
                c.rgb *= i.color.rgb * i.color.a;
                c.a *= i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                float inside = UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                c *= inside;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
