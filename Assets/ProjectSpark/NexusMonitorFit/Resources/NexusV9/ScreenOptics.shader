Shader "ProjectSpark/NexusMonitor/SpectralOpticalGlass"
{
 Properties
 {
  [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Motion ("Reflection motion", Range(0,1)) = 1
  _Strength ("Glass strength", Range(0,1)) = .35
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
  Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct v2f {float4 vertex:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float2 local:TEXCOORD1;};
   float4 _Color,_ClipRect;float _Motion,_Strength;
   v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.local=v.vertex.xy;o.color=v.color*_Color;o.uv=v.uv;return o;}
   float4 frag(v2f i):SV_Target{
    float2 uv=saturate(i.uv);
    float shift=.015*sin(_Time.y*.24)*_Motion;
    float boxCoord=(uv.x+uv.y*.32-.66+shift)*2.7;float softbox=exp(-boxCoord*boxCoord);
    float top=pow(uv.y,4);
    float edge=pow(abs(uv.x-.5)*2,9)*.004;
    float scan=pow(saturate(1-abs(uv.y-frac(_Time.y*.055))*70),2)*_Motion;
    float a=(softbox*top*.035+edge+scan*.015)*_Strength*i.color.a;
    #ifdef UNITY_UI_CLIP_RECT
    a*=UnityGet2DClipping(i.local,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(a-.001);
    #endif
    return float4(.21,.64,1.0,a);
   }
   ENDCG
  }
 }
 Fallback Off
}
