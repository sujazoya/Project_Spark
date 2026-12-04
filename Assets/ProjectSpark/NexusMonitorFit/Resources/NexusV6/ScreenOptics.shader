Shader "ProjectSpark/NexusMonitor/ScreenOptics"
{
 Properties
 {
  [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Motion ("Motion enabled", Range(0,1)) = 1
  _Strength ("Optical strength", Range(0,1)) = 0.55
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
  Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass
  {
   Name "NEXUS_OPTICS"
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 2.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
   struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float4 localPosition:TEXCOORD1; };
   fixed4 _Color; float _Motion, _Strength; float4 _ClipRect;
   v2f vert(appdata v) { v2f o; o.localPosition=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color*_Color; o.uv=v.uv; return o; }
   fixed4 frag(v2f i):SV_Target
   {
    float2 uv=saturate(i.uv);
    // Broad optical reflection and slow, low-opacity diagnostic sweep; no invented telemetry.
    float upper = pow(saturate(uv.y), 5.0) * (0.35 + 0.65 * saturate(1.0-abs(uv.x-0.4)*1.7));
    float scanCenter = frac(_Time.y*0.065);
    float sweep = pow(saturate(1.0-abs(uv.y-scanCenter)*26.0), 2.0)*_Motion;
    float glint = pow(saturate(1.0-abs(uv.x+uv.y*0.38-0.66)*3.3),3.0)*upper;
    float opacity = saturate((upper*0.033+glint*0.021+sweep*0.025)*_Strength)*i.color.a;
    #ifdef UNITY_UI_CLIP_RECT
    opacity *= UnityGet2DClipping(i.localPosition.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(opacity-0.001);
    #endif
    return fixed4(0.43,0.77,0.95,opacity);
   }
   ENDCG
  }
 }
 Fallback Off
}
