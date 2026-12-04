Shader "ProjectSpark/NexusMonitor/InstrumentSurface"
{
 Properties
 {
  [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Accent ("Instrument accent", Color) = (0.16,0.72,0.91,1)
  _Size ("Design size", Vector) = (300,200,0,0)
  _Kind ("Surface profile", Float) = 0
  _Detail ("Surface detail", Range(0,1)) = 1
  _Finish ("Finish: 0 graphite, 1 titanium", Range(0,1)) = 0
  _Motion ("Edge motion", Range(0,1)) = 1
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
   Name "NEXUS_MACHINED_SURFACE"
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
   struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float4 localPosition:TEXCOORD1; };
   fixed4 _Color, _Accent;
   float4 _Size, _ClipRect;
   float _Kind, _Detail, _Finish, _Motion;
   v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.localPosition=v.vertex;o.color=v.color*_Color;o.uv=v.uv;return o;}
   float Chamfer(float2 p,float2 halfSize,float cut)
   {float2 d=abs(p)-halfSize;return max(max(d.x,d.y),(d.x+d.y+cut)*0.70710678);}
   float Band(float d,float center,float width,float aa){return 1.0-smoothstep(width,width+aa,abs(d-center));}
   float NexusSurfaceHash(float2 p){float3 h=frac(p.xyx*0.1031);h+=dot(h,h.yzx+33.33);return frac((h.x+h.y)*h.z);}
   fixed4 frag(v2f i):SV_Target
   {
    float2 uv=saturate(i.uv), size=max(_Size.xy,float2(16,16));
    float2 p=(uv-0.5)*size;
    float isNav=step(0.5,_Kind)*(1.0-step(2.5,_Kind));
    float selected=step(1.5,_Kind)*(1.0-step(2.5,_Kind));
    float isBanner=step(2.5,_Kind)*(1.0-step(3.5,_Kind));
    float isFooter=step(3.5,_Kind)*(1.0-step(4.5,_Kind));
    float isRail=step(4.5,_Kind);
    float cut=min(15.0,min(size.x,size.y)*0.18);
    float d=Chamfer(p,size*0.5-2.0,cut);
    float aa=max(0.65,fwidth(d)*0.9);
    float shape=1.0-smoothstep(-aa,aa,d);
    float rim=1.0-smoothstep(5.0,7.0,-d);
    float inset=1.0-smoothstep(-7.0,-5.0,d);
    float3 accent=max(_Accent.rgb,float3(0.04,0.09,0.12));
    // Directional light across the machined bevel, with a deep dark lower return.
    float lit=saturate(0.40+uv.y*0.58-uv.x*0.12);
    float broad=pow(saturate(1.0-abs(uv.x+uv.y*0.6-0.72)),4.0);
    float3 steel=lerp(float3(0.065,0.095,0.12),float3(0.26,0.32,0.35),_Finish);
    float3 bevel=steel*(0.50+lit*0.72+broad*0.28);
    // Smoked glass, with the header recess illuminated independently of the frame.
    float3 glass=lerp(float3(0.010,0.025,0.039),float3(0.028,0.055,0.075),uv.y*uv.y);
    float headerHeight=lerp(42.0,15.0,max(isNav,isFooter));
    float header=smoothstep(size.y-headerHeight-9.0,size.y-headerHeight+5.0,uv.y*size.y);
    glass+=accent*header*(0.030+0.065*isBanner)*(1.0-isRail*0.75);
    glass+=accent*(selected*0.12+isNav*0.018)*(0.30+0.70*uv.y);
    // Fine etched finish, attenuated by pixel footprint to avoid aliasing when minimized.
    float density=saturate(1.0-fwidth(p.y)*0.30)*_Detail;
    float brushed=0.0,micro=0.0;
    if(_Detail>0.001){brushed=(NexusSurfaceHash(float2(floor(p.y*0.92),floor(p.x*0.025)))-0.5)*0.018*density;micro=(NexusSurfaceHash(floor(p*0.45))-0.5)*0.008*density;}
    bevel+=brushed+micro;glass+=micro*0.55;
    float3 col=lerp(glass,bevel,rim);
    col+=Band(d,-1.0,0.65,aa)*float3(0.13,0.18,0.22)*lit;
    col+=Band(d,-5.7,0.7,aa)*accent*(0.20+selected*0.65);
    col*=1.0-Band(d,-8.0,0.65,aa)*0.28;
    // Short illuminated corners and a broad moving reflection restricted to the bevel.
    float corner=saturate((abs(p.x)/(size.x*0.5)-0.69)*4.0)*saturate((abs(p.y)/(size.y*0.5)-0.50)*3.0);
    float travel=pow(saturate(1.0-abs(uv.x-frac(_Time.y*0.058+size.x*0.001))*4.0),3.0)*_Motion;
    float edge=Band(d,-3.8,0.75,aa);
    col+=accent*edge*(0.10+corner*0.45+travel*0.23+selected*0.42);
    float selectedRail=step(uv.x,0.045)*(1.0-smoothstep(-12.0,-9.0,d))*selected;
    col+=accent*selectedRail*0.7;
    // A quiet optical sheen within the face, not an opaque wash over the text.
    col+=accent*inset*broad*0.023;
    float a=shape*i.color.a;
    #ifdef UNITY_UI_CLIP_RECT
    a*=UnityGet2DClipping(i.localPosition.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(a-0.001);
    #endif
    return fixed4(saturate(col*i.color.rgb),a);
   }
   ENDCG
  }
 }
 Fallback Off
}
