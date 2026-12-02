#ifndef SPARK_VFX_GRAPH_FUNCTIONS_INCLUDED
#define SPARK_VFX_GRAPH_FUNCTIONS_INCLUDED
void SparkPulse_float(float U,float TimeValue,float Speed,float Direction,float Repeats,out float Pulse){float p=frac(U*Repeats-TimeValue*Speed*Direction);Pulse=pow(saturate(1-abs(p-.5)*2),7);}
void SparkFresnel_float(float3 Normal,float3 View,float Power,out float Mask){Mask=pow(saturate(1-dot(normalize(Normal),normalize(View))),max(.01,Power));}
void SparkScan_float(float2 UV,float Phase,float Width,out float Mask){Mask=exp(-abs(UV.y-Phase)/max(.001,Width));}
void SparkGrid_float(float2 UV,float Density,float Width,out float Mask){float2 p=abs(frac(UV*Density)-.5);Mask=1-smoothstep(Width,Width*2,min(p.x,p.y));}
void SparkThermal_float(float NormalizedVisualTemperature,out float3 Color){float t=saturate(NormalizedVisualTemperature);Color=lerp(lerp(float3(.04,.1,.7),float3(1,.15,.02),saturate(t*2)),float3(1,1,.65),saturate(t*2-1));}
#endif
