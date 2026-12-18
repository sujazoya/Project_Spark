Shader "ProjectSpark/CircuitGate/UI"
{
    Properties
    {
        _MainTex ("Baked circuit plate", 2D) = "white" {}
        _TraceTex ("Circuit route map", 2D) = "black" {}
        _Coverage ("Gate coverage", Range(0,1)) = 0
        _Clock ("Unscaled clock", Float) = 0
        _Progress ("Progress (-1 indeterminate)", Float) = -1
        _Aspect ("Screen aspect", Float) = 1.777778
        _Confirm ("Confirmation pulse", Range(0,1)) = 0
        _Quality ("Visual quality", Range(0,1)) = 1
        _SafeRect ("Safe content rect", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _TraceTex;
            float _Coverage, _Clock, _Progress, _Aspect, _Confirm, _Quality;
            float4 _SafeRect;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o; }
            float ring(float r,float radius,float width)
            { return 1-smoothstep(width, width+1.2, abs(r-radius)); }
            float edgeSeg(float a,float n,float fraction)
            { return 1-smoothstep(fraction-.025,fraction+.025,frac(a*n)); }
            fixed4 frag(v2f i):SV_Target
            {
                float2 uv=i.uv;
                float diag=abs(uv.x-.5+(uv.y-.5)*.195);
                float gate=(1-saturate(_Coverage))*.598;
                float opacity=smoothstep(gate-.002,gate+.002,diag);
                if (_Coverage <= .0001) return 0;
                if (_Coverage >= .9999) opacity=1;
                clip(opacity-.001);

                float2 fit=float2(max(_Aspect/1.7777778,1),max(1.7777778/max(_Aspect,.01),1));
                float2 safeUV=(uv-_SafeRect.xy)/max(_SafeRect.zw,.001);
                float2 au=(safeUV-.5)*fit+.5;
                float inside=step(0,au.x)*step(au.x,1)*step(0,au.y)*step(au.y,1);
                float3 rgb=lerp(float3(.018,.035,.052),tex2D(_MainTex,saturate(au)).rgb,inside);
                if (_Quality>.25) {
                float4 route=tex2D(_TraceTex,saturate(au));
                float pulse=1-smoothstep(.02,.105,abs(frac(route.r-_Clock*.38+route.g)-.5));
                float3 signal=lerp(float3(.18,.91,.92),float3(1,.58,.20),route.b);
                rgb+=inside*route.a*pulse*signal*.9; }

                float2 px=au*float2(1280,720);
                float2 p=px-float2(640,374);
                float r=length(p);
                float a=frac(atan2(p.x,p.y)/6.2831853+1);
                float lit=_Progress>=0 ? step(a,saturate(_Progress)) :
                    (1-smoothstep(.02,.22,abs(frac(a-_Clock*.18)-.5)));
                rgb+=inside*float3(.12,.62,.68)*ring(r,199,3.8)*edgeSeg(a,32,.73)*lit;
                float rotor=edgeSeg(frac(a-_Clock*.105),3,.39);
                rgb+=inside*float3(.14,.42,.47)*(ring(r,161,1.5)*rotor+ring(r,169,.8)*rotor*.75);
                if (_Quality>.75) rgb+=inside*float3(.08,.22,.28)*ring(r,153,.8)*edgeSeg(frac(a+_Clock*.075),3,.24);

                // Original energy emblem, formed from two triangles.
                float2 q=p-float2(3,15);
                float2 v0=float2(13,62),v1=float2(-32,3),v2=float2(7,3);
                float2 v3=float2(-19,-49),v4=float2(35,20),v5=float2(-4,20);
                float t0=(v1.x-v0.x)*(q.y-v0.y)-(v1.y-v0.y)*(q.x-v0.x);
                float t1=(v2.x-v1.x)*(q.y-v1.y)-(v2.y-v1.y)*(q.x-v1.x);
                float t2=(v0.x-v2.x)*(q.y-v2.y)-(v0.y-v2.y)*(q.x-v2.x);
                float b0=step(0,min(t0,min(t1,t2)));
                float u0=(v4.x-v3.x)*(q.y-v3.y)-(v4.y-v3.y)*(q.x-v3.x);
                float u1=(v5.x-v4.x)*(q.y-v4.y)-(v5.y-v4.y)*(q.x-v4.x);
                float u2=(v3.x-v5.x)*(q.y-v5.y)-(v3.y-v5.y)*(q.x-v5.x);
                float b1=step(0,min(u0,min(u1,u2)));
                // Connector joins the triangles; luminous gradient.
                float joint=step(-4,q.x)*step(q.x,7)*step(3,q.y)*step(q.y,20);
                float bolt=max(joint,max(b0,b1))*inside;
                rgb=lerp(rgb,lerp(float3(.10,.65,.70),float3(.72,.98,.98),saturate((q.y+52)/114)),bolt);
                if (_Quality>.75) rgb+=inside*float3(.025,.075,.085)*exp(-r*r/2500)*(0.75+.25*sin(_Clock*2.5));
                // High-quality orbital scan and metallic shutter accents. No full-screen flashes.
                if (_Quality>.75)
                {
                    float orbital=1-smoothstep(.008,.07,abs(frac(a-_Clock*.11+.5)-.5));
                    rgb+=inside*float3(.06,.23,.29)*ring(r,185,2.0)*orbital;
                    float sweep=1-smoothstep(1,14,abs(px.y-(frac(_Clock*.085)*720)));
                    rgb+=inside*float3(.008,.023,.027)*sweep;
                }
                float cr=108+122*saturate(_Confirm);
                rgb+=inside*float3(.26,.82,.78)*ring(r,cr,2)*(1-_Confirm)*step(.001,_Confirm);

                // Actual progress or an indeterminate moving segment.
                float bar=smoothstep(407,409,px.x)*(1-smoothstep(871,873,px.x))*smoothstep(77,79,px.y)*(1-smoothstep(85,87,px.y))*inside;
                float bx=saturate((px.x-408)/464);
                float bl=_Progress>=0?step(bx,saturate(_Progress)):1-smoothstep(.025,.14,abs(frac(bx-_Clock*.4)-.5));
                rgb=lerp(rgb,lerp(float3(.065,.14,.18),float3(.15,.72,.76),bl),bar);
                float border=1-smoothstep(.001,.010,abs(diag-gate));
                float shutterAccent=(1-smoothstep(.003,.022,abs(diag-gate)))*step(_Coverage,.998);
                rgb+=float3(.015,.08,.09)*shutterAccent;
                rgb=lerp(rgb,float3(.32,.9,.92),border*step(_Coverage,.998)*.92);
                return fixed4(saturate(rgb),opacity);
            }
            ENDCG
        }
    }
}
