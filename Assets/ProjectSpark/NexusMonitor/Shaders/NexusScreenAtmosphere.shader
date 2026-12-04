Shader "ProjectSpark/Nexus/ScreenAtmosphere"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _GlowColor ("Screen glow", Color) = (0.05,0.65,0.95,1)
        _ScanIntensity ("Scan intensity", Range(0,0.2)) = 0.018
        _SweepIntensity ("Sweep intensity", Range(0,0.2)) = 0.028
        _Speed ("Sweep speed", Range(0,2)) = 0.12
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float4 local:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float4 _Color,_GlowColor,_ClipRect;
            float _ScanIntensity,_SweepIntensity,_Speed;
            v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float scan=0.5+0.5*sin(i.uv.y*1050.0);
                float vignette=pow(saturate(length((i.uv-.5)*float2(1.1,.8))),2.0);
                float sweep=exp(-abs(i.uv.y-frac(_Time.y*_Speed))*24.0);
                float edge=pow(saturate(abs(i.uv.x-.5)*2),6);
                float glass=pow(saturate(1.0-abs(i.uv.y-.94)*3.5),5.0)*0.014;
                float specular=pow(saturate(1.0-abs(i.uv.y-(.88+.08*i.uv.x))*7),4)*.008;
                fixed4 c=fixed4(_GlowColor.rgb, saturate((scan*_ScanIntensity+sweep*_SweepIntensity+edge*.018+glass+specular+vignette*.006)*i.color.a));
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
