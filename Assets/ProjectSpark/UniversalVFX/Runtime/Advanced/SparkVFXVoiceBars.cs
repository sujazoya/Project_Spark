using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    /// <summary>RectTransform-only waveform presentation. Input is supplied by the voice system, not simulated speech.</summary>
    public sealed class SparkVFXVoiceBars:MonoBehaviour {
        public RectTransform[] bars;[Min(1)]public float minHeight=2,maxHeight=36;[Min(.01f)]public float response=14;float target,current;
        public void SetAmplitude(float normalized){target=float.IsNaN(normalized)||float.IsInfinity(normalized)?0:Mathf.Clamp01(normalized);}
        void LateUpdate(){if(bars==null)return;current=Mathf.Lerp(current,target,1-Mathf.Exp(-response*Time.unscaledDeltaTime));for(int i=0;i<bars.Length;i++){var b=bars[i];if(!b)continue;float v=current*(.45f+.55f*Mathf.Abs(Mathf.Sin(Time.unscaledTime*9+i*1.7f)));b.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Lerp(minHeight,Mathf.Max(minHeight,maxHeight),v));}}
        void OnDisable(){target=current=0;if(bars!=null)foreach(var b in bars)if(b)b.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,minHeight);}
    }
}
