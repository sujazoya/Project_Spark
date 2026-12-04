Shader "ProjectSpark/Final/DigitalFace" {
 Properties { _FaceTex("Face",2D)="black"{} _FaceReady("Ready",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_FaceTex); SAMPLER(sampler_FaceTex);
 CBUFFER_START(UnityPerMaterial)
 float _FaceReady;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; }; struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
 V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target {half4 c=SAMPLE_TEXTURE2D(_FaceTex,sampler_FaceTex,i.uv);return half4(c.rgb*1.6,c.a*_FaceReady);}
 ENDHLSL
 } }
}
