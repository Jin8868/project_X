Shader "Game/UI/PurpleBorderFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlowColor ("Flow Highlight Color", Color) = (1, 0.92, 1, 1)
        _FlowSpeed ("Clockwise Speed (rev/s)", Range(0.1, 2.0)) = 0.48
        _TrailLength ("Trail Arc Length", Range(0.08, 0.48)) = 0.32
        _BaseAlpha ("Ambient Border Alpha", Range(0.0, 1.0)) = 0.26
        _FlowIntensity ("Beam Boost", Range(0.0, 3.0)) = 1.45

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
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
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
        Blend SrcAlpha OneMinusSrcAlpha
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

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 localUV  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float2 localUV       : TEXCOORD1;
                float4 worldPosition : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _FlowColor;
            float _FlowSpeed;
            float _TrailLength;
            float _BaseAlpha;
            float _FlowIntensity;
            float _PurpleFlowTime;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.localUV = v.localUV;
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 texColor = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                // 以 RectTransform 归一化坐标（uv1）计算从 12 点钟起顺时针递增的角度，完全不受图集 UV 偏移影响。
                float2 centered = IN.localUV - float2(0.5, 0.5);
                float angle01 = frac(atan2(centered.x, centered.y) * 0.15915494 + 1.0);

                float t = _PurpleFlowTime > 0.0001 ? _PurpleFlowTime : _Time.y;
                float head1 = frac(t * _FlowSpeed);
                float dist1 = frac(head1 - angle01 + 1.0);
                float trail1 = pow(saturate(1.0 - dist1 / max(0.01, _TrailLength)), 2.1)
                    * step(dist1, _TrailLength);

                // 对角对称双道流光，保证方框四周节奏均衡高级。
                float head2 = frac(head1 + 0.5);
                float dist2 = frac(head2 - angle01 + 1.0);
                float trail2 = pow(saturate(1.0 - dist2 / max(0.01, _TrailLength)), 2.1)
                    * step(dist2, _TrailLength);

                float beam = saturate(trail1 + trail2);

                half4 color = texColor;
                color.rgb = lerp(texColor.rgb, _FlowColor.rgb, beam * 0.78) * (1.0 + beam * _FlowIntensity);
                color.a = texColor.a * saturate(_BaseAlpha + beam * 0.92);

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
