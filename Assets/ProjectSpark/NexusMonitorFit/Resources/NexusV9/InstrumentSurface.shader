Shader "ProjectSpark/NexusMonitor/SpectralCockpitSurface"
{
 Properties
 {
  [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Accent ("State accent", Color) = (0.38,0.76,0.83,1)
  _Size ("Design dimensions", Vector) = (300,200,0,0)
  _Kind ("Profile", Float) = 0
  _Detail ("Microfinish", Range(0,1)) = 1
  _Finish ("Graphite to titanium", Range(0,1)) = 0.18
  _Motion ("Reflection motion", Range(0,1)) = 1
  _MicroTex ("Linear microfinish: brushed / grain / roughness", 2D) = "gray" {}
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
   Name "NEXUS_SPECTRAL_COCKPIT"
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
   struct v2f { float4 vertex:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float4 localPosition:TEXCOORD1; float4 mask:TEXCOORD2; };
   float4 _Color,_Accent,_Size,_ClipRect;
   float _Kind,_Detail,_Finish,_Motion,_UIMaskSoftnessX,_UIMaskSoftnessY;
   sampler2D _MicroTex;
   v2f vert(appdata v){
    v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.localPosition=v.vertex;o.color=v.color*_Color;o.uv=v.uv;
    float2 px=o.vertex.w/ max(abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy)),float2(.0001,.0001));
    float4 cr=clamp(_ClipRect,-2e10,2e10);
    o.mask=float4(v.vertex.xy*2-cr.xy-cr.zw,.25/(.25*float2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(px)));
    return o;
   }
   float RoundedBox(float2 p,float2 h,float r){float2 q=abs(p)-h;return max(max(q.x,q.y),(q.x+q.y+r)*.70710678);}
   float Band(float d,float c,float w,float a){return 1-smoothstep(w,w+a,abs(d-c));}
   float Profile(float k){return 1-step(.5,abs(_Kind-k));}
   float3 DisplayRGB(float3 c){
    #ifndef UNITY_COLORSPACE_GAMMA
    return GammaToLinearSpace(saturate(c));
    #else
    return saturate(c);
    #endif
   }
   float4 frag(v2f i):SV_Target
   {
    float2 uv=saturate(i.uv),size=max(_Size.xy,float2(16,16)),p=(uv-.5)*size;
    float button=Profile(1)+Profile(2),selected=Profile(2),banner=Profile(3),footer=Profile(4),rail=Profile(5);
    float radius=min(20.0,min(size.x,size.y)*.22), rimWidth=lerp(9.0,5.5,max(button,footer));
    float2 h=size*.5-3.0;
    float d=RoundedBox(p,h,radius),aa=max(.65,fwidth(d)*.85),inside=-d;
    float shape=1-smoothstep(-aa,aa,d);
    float2 grad=float2(RoundedBox(p+float2(.5,0),h,radius)-RoundedBox(p-float2(.5,0),h,radius),RoundedBox(p+float2(0,.5),h,radius)-RoundedBox(p-float2(0,.5),h,radius));
    grad/=max(length(grad),.001);
    float3 accent=saturate(_Accent.rgb);
    #ifndef UNITY_COLORSPACE_GAMMA
    accent=LinearToGammaSpace(accent);
    #endif
    float3 micro=.5;
    if(_Detail>.001)micro=tex2D(_MicroTex,p/256.0).rgb;
    float3 metal=lerp(float3(.075,.12,.19),float3(.34,.43,.54),_Finish);
    metal*=.65+.55*saturate(dot(grad,normalize(float2(-.4,.8))));
    metal+=(micro.r-.5)*.09*_Detail;
    float3 glass=lerp(float3(.008,.022,.051),float3(.029,.095,.168),pow(uv.y,2.5));
    float2 grid=abs(frac(p/24.0+.5)-.5)*24;
    float lattice=1-smoothstep(.35,1.1,min(grid.x,grid.y));
    glass+=lattice*float3(.012,.033,.049)*_Detail*(1-button);
    float header=smoothstep(size.y-48,size.y-43,uv.y*size.y)*(1-max(button,footer))*(1-rail);
    glass+=header*float3(.027,.073,.115)+selected*accent*.13;
    glass+=accent*exp(-max(inside-rimWidth,0)/13.0)*(.10+.20*selected);
    float bevel=1-smoothstep(rimWidth-1,rimWidth+1,inside);
    float3 col=lerp(glass,metal,bevel);
    col+=Band(d,-1.4,.65,aa)*float3(.27,.42,.57);
    col+=Band(d,-rimWidth,.85,aa)*accent*(.54+.44*selected);
    col+=exp(-abs(inside-rimWidth)/3.8)*accent*(.19+.26*selected);
    float corner=smoothstep(.70,.96,abs(p.x)/max(h.x,1))*smoothstep(.48,.9,abs(p.y)/max(h.y,1));
    float warm=corner*step(0,p.x*p.y)*(1-button)*max(rail,max(banner,footer));
    col+=Band(d,-4.0,1.3,aa)*lerp(accent,float3(1,.39,.055),warm)*(.25+corner*.65);
    float travel=.5+.5*cos(uv.x*12-_Time.y*1.1);
    col+=Band(d,-rimWidth,1.0,aa)*accent*travel*.17*_Motion*_Detail;
    float outerGlow=exp(-max(d,0)/1.8)*(1-shape)*(.18+.24*selected);
    float alpha=saturate(shape+outerGlow)*i.color.a;
    col=(col*shape+accent*outerGlow)/max(shape+outerGlow,.001);
    #ifdef UNITY_UI_CLIP_RECT
    float2 mask=saturate((_ClipRect.zw-_ClipRect.xy-abs(i.mask.xy))*i.mask.zw);alpha*=mask.x*mask.y;
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(alpha-.001);
    #endif
    return float4(DisplayRGB(col)*i.color.rgb,alpha);
   }
   ENDCG
  }
 }
 Fallback Off
}
