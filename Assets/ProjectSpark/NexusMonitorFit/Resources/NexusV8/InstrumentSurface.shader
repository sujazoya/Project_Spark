Shader "ProjectSpark/NexusMonitor/PhotometricSurface"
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
   Name "NEXUS_SATIN_GLASS"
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
   float RoundedBox(float2 p,float2 h,float r){float2 q=abs(p)-h+r;return length(max(q,0.0))+min(max(q.x,q.y),0.0)-r;}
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
    float radius=min(9.5,min(size.x,size.y)*.17), rimWidth=lerp(5.4,4.2,max(button,footer));
    float2 h=size*.5-2.0;
    float d=RoundedBox(p,h,radius),aa=max(.55,fwidth(d)*.8);
    float shape=1-smoothstep(-aa,aa,d),inside=-d;
    float2 grad=float2(RoundedBox(p+float2(.5,0),h,radius)-RoundedBox(p-float2(.5,0),h,radius),RoundedBox(p+float2(0,.5),h,radius)-RoundedBox(p-float2(0,.5),h,radius));
    grad/=max(length(grad),.001);
    float bevel=1-smoothstep(rimWidth-1,rimWidth+1,inside);
    float slope=sin(saturate(inside/rimWidth)*3.14159265);
    float3 n=normalize(float3(grad*slope*.90,1));
    float3 light=normalize(float3(-.42,.71,.80));
    float3 halfV=normalize(light+float3(0,0,1));
    float diffuse=saturate(dot(n,light));
    float3 micro=0.5;
    if(_Detail>.001)micro=tex2D(_MicroTex,p/256.0).rgb;
    float rough=lerp(.46,.62,micro.b)*lerp(1,.78,_Finish);
    float spec=pow(saturate(dot(n,halfV)),lerp(46,13,rough));
    float3 metal=lerp(float3(.19,.21,.22),float3(.44,.46,.47),_Finish);
    metal*=.54+.47*diffuse;
    metal+=spec*(.12+.12*_Finish);
    metal+=(micro.r-.5)*.075*_Detail+(micro.g-.5)*.035*_Detail;
    float3 accent=saturate(_Accent.rgb);
    #ifndef UNITY_COLORSPACE_GAMMA
    accent=LinearToGammaSpace(accent);
    #endif
    // Recessed OLED face, neutral charcoal rather than blue neon.
    float boxCoord=(uv.x+.36*uv.y-.73)*2.1;float softbox=exp(-boxCoord*boxCoord);
    float top=pow(uv.y,2.6);
    float3 glass=lerp(float3(.043,.052,.058),float3(.099,.119,.127),top);
    glass+=softbox*top*.022;
    glass+=(micro.g-.5)*.016*_Detail;
    float3 coated=lerp(float3(.105,.116,.12),float3(.19,.20,.20),_Finish*.6);
    coated*=.86+.14*uv.y;
    coated+=(micro.g-.5)*.038*_Detail;
    float3 face=lerp(glass,coated,rail*.84+button*.55);
    face+=selected*accent*.075;
    float header=smoothstep(size.y-48,size.y-43,uv.y*size.y)*(1-max(button,footer))*(1-rail);
    face+=header*.019+banner*.013;
    float recess=exp(-max(inside-rimWidth,0)*.72);
    face*=1-.42*recess;
    float3 col=lerp(face,metal,bevel);
    col+=Band(d,-.8,.33,aa)*(.12+.15*max(0,dot(grad,light.xy)));
    col*=1-.45*Band(d,-rimWidth-.6,.45,aa);
    // Only selected control gets a bright hardware-like inset light pipe.
    float barD=RoundedBox(p-float2(-size.x*.5+9,0),float2(1.5,size.y*.25),1.2);
    float bar=1-smoothstep(-aa,aa,barD);
    col=lerp(col,accent,bar*selected*.87);
    // A tiny non-diagnostic specular change; no synthetic scanning animation.
    col+=bevel*spec*_Motion*(.006+.004*sin(_Time.y*.35));
    float shadow=(1-smoothstep(0,2.3,d))*0.32*(1-shape);
    float alpha=saturate(shape+shadow)*i.color.a;
    col*=shape/max(shape+shadow,.001);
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
