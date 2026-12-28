// The white sticker border round a sprite's silhouette, drawn at run time: the max of the sprite's
// alpha over a disc of _Radius texels, in white. The hero's driver loop uses it under the kart
// body, so the border follows the waving arm (a baked one could not: it would be one per body).
Shader "Candy Kart/Sticker Outline (UI)"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Radius ("Radius (texels)", Float) = 10

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _Radius;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 r = _MainTex_TexelSize.xy * _Radius;
                float a = tex2D(_MainTex, i.texcoord).a;
                // Two rings of 12 taps: the outer one sets the reach, the inner one fills thin gaps.
                [unroll] for (int k = 0; k < 12; k++)
                {
                    float t = k * 0.5235988;   // 30 degrees
                    float2 d = float2(cos(t), sin(t));
                    a = max(a, tex2D(_MainTex, i.texcoord + d * r).a);
                    a = max(a, tex2D(_MainTex, i.texcoord + d * r * 0.55).a);
                }
                a = saturate(a * 1.6);   // a solid edge, softened by the sampled alpha's own falloff
                fixed4 c = fixed4(a, a, a, a) * i.color.a;
                c.rgb *= i.color.rgb;
                #ifdef UNITY_UI_CLIP_RECT
                c *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
