using UnityEngine;
using ProjectSpark.SparkV5.Pro;
namespace ProjectSpark.FinalCharacter
{
    [DefaultExecutionOrder(2010)]
    public sealed class SparkFinalFace : MonoBehaviour
    {
        public SparkProCharacter character;
        SparkFinalFaceSignals signals;
        public Renderer display;
        public SparkNativeWireCinematic cinematic;
        public bool showActionIndicator=true;
        public bool previewViseme; public SparkMouth mouthShape=SparkMouth.Ah;
        public bool preview;
        public SparkState previewState;
        [Range(0,1)] public float previewMouth=.6f;
        public const int W=80,H=48;
        Texture2D texture; Color32[] pixels; MaterialPropertyBlock block; LineRenderer nativeMouth; float nextMouthLookup, mouthWidth=10, mouthHeight=2;
        readonly float[] audio=new float[256]; float next,blinkAt,blinkEnd,mouth;
        static readonly Color32 Cyan=new Color32(60,225,255,255), Green=new Color32(86,255,126,255), Amber=new Color32(255,165,44,255), Red=new Color32(255,65,45,255);
        void Awake(){signals=GetComponent<SparkFinalFaceSignals>();if(!cinematic)cinematic=GetComponent<SparkNativeWireCinematic>();texture=new Texture2D(W,H,TextureFormat.RGBA32,false){name="Spark live face",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp}; pixels=new Color32[W*H];block=new MaterialPropertyBlock();blinkAt=Time.unscaledTime+2;}
        void OnDestroy(){if(texture)Destroy(texture);}
        void Rect(int x,int y,int w,int h,Color32 c){for(int j=Mathf.Max(0,y);j<Mathf.Min(H,y+h);j++)for(int i=Mathf.Max(0,x);i<Mathf.Min(W,x+w);i++)pixels[j*W+i]=c;}
        void LateUpdate()
        {
            if(!display||!texture||Time.unscaledTime<next)return; float now=Time.unscaledTime; next=now+.05f;
            System.Array.Clear(pixels,0,pixels.Length);
            SparkState s=preview?previewState:character?character.State:SparkState.Idle;
            if(!preview&&signals){switch(signals.Current){case SparkFinalFaceSignals.Signal.Critical:case SparkFinalFaceSignals.Signal.Warning:s=SparkState.Warning;break;case SparkFinalFaceSignals.Signal.Blocked:case SparkFinalFaceSignals.Signal.Question:s=SparkState.Thinking;break;case SparkFinalFaceSignals.Signal.Measurement:s=SparkState.Diagnosing;break;case SparkFinalFaceSignals.Signal.VerifiedSuccess:s=SparkState.Success;break;case SparkFinalFaceSignals.Signal.Working:s=SparkState.Examining;break;}}
            if(!preview&&character&&character.WarningActive)s=SparkState.Warning;
            bool talking=preview?s==SparkState.Speaking:character&&character.Voice&&character.Voice.isPlaying;
            float amp=0; if(preview&&talking)amp=previewMouth; else if(talking){character.Voice.GetOutputData(audio,0);for(int i=0;i<audio.Length;i++)amp+=audio[i]*audio[i];amp=Mathf.Clamp01(Mathf.Sqrt(amp/audio.Length)*8);}
            mouth=talking?Mathf.Lerp(mouth,preview?amp:Mathf.Max(amp,character?character.VisualVoiceOpening:0f),.55f):0;
            Color32 c=s==SparkState.Warning?Red:s==SparkState.Success?Green:s==SparkState.Diagnosing?Amber:Cyan;
            if(now>=blinkAt){blinkEnd=now+.12f;blinkAt=now+Random.Range(2.6f,5.1f);} int eyeH=now<blinkEnd?2:s==SparkState.Thinking?7:13; if(!preview&&character)eyeH=Mathf.Max(2,Mathf.RoundToInt(eyeH*Mathf.Clamp01(character.VisualEyeOpening)));
            int shift=0;if(character&&character.FocusTarget){Vector3 d=transform.InverseTransformPoint(character.FocusTarget.position);shift=Mathf.Clamp(Mathf.RoundToInt(d.x*4),-5,5);}
            if(s==SparkState.Warning){Rect(37,23,6,19,c);Rect(37,13,6,5,c);}
            else if(s==SparkState.Diagnosing||s==SparkState.Examining){for(int i=0;i<32;i++){float a=i*Mathf.PI/16;Rect(39+Mathf.RoundToInt(Mathf.Cos(a)*16),24+Mathf.RoundToInt(Mathf.Sin(a)*16),2,2,c);}float t=now*3;for(int i=0;i<16;i++)Rect(40+Mathf.RoundToInt(Mathf.Cos(t)*i),24+Mathf.RoundToInt(Mathf.Sin(t)*i),2,2,c);}
            else if(s==SparkState.Listening&&!talking){for(int i=0;i<13;i++){int h=3+Mathf.RoundToInt(20*Mathf.Abs(Mathf.Sin(now*5+i*.8f))*Mathf.Sin((i+1)*Mathf.PI/14));Rect(8+i*5,24-h/2,3,h,c);}}
            else
            {
                for(int eye=0;eye<2;eye++){int x=20+eye*28+shift;for(int row=0;row<eyeH;row+=3)for(int col=0;col<12;col+=3)Rect(x+col,30-eyeH/2+row,2,2,c);for(int i=0;i<14;i++)Rect(x-1+i,39+Mathf.RoundToInt(3*Mathf.Sin(i*Mathf.PI/13)),1,2,c);}
                if(talking){int h=1+Mathf.RoundToInt(mouth*10),w=10;
                    if(!preview&&character){
                        if(!nativeMouth&&now>=nextMouthLookup){nextMouthLookup=now+1;var anchor=character.GetAnchor("MouthPivot");if(anchor)nativeMouth=anchor.GetComponent<LineRenderer>();}
                        // Read the existing speech scheduler's actual animated mouth geometry, even though its renderer is hidden.
                        if(nativeMouth&&nativeMouth.positionCount==32){float width=Vector3.Distance(nativeMouth.GetPosition(0),nativeMouth.GetPosition(16));float height=Vector3.Distance(nativeMouth.GetPosition(8),nativeMouth.GetPosition(24));if(width>1e-6f){float ratio=height/width;float targetW=Mathf.Lerp(13,5,Mathf.Clamp01((ratio-.06f)/1.05f));mouthWidth=Mathf.Lerp(mouthWidth,targetW,.7f);mouthHeight=Mathf.Lerp(mouthHeight,Mathf.Clamp(ratio*targetW,0,11),.7f);w=Mathf.RoundToInt(mouthWidth);h=Mathf.RoundToInt(mouthHeight);}}
                    }
                    if(preview&&previewViseme){switch(mouthShape){case SparkMouth.Rest:case SparkMouth.MBP:h=0;w=8;break;case SparkMouth.Ee:case SparkMouth.S:h=2;w=13;break;case SparkMouth.Oo:case SparkMouth.Ooh:h=9;w=5;break;case SparkMouth.FV:h=1;w=10;break;case SparkMouth.Ai:case SparkMouth.Eh:h=5;w=12;break;}}
                    for(int x=-w;x<=w;x++){int y=Mathf.RoundToInt(h*Mathf.Sqrt(Mathf.Max(0,1-x*x/(float)(w*w))));Rect(40+x,13-y,1,2*y+1,c);}}
                else if(s==SparkState.Thinking||s==SparkState.Waiting){for(int i=0;i<3;i++)if(i<1+(int)(now*3)%3)Rect(31+i*8,13,4,3,c);}
                else if(s==SparkState.Observing){Rect(33,13,14,3,c);}
                else if(s==SparkState.Walking){Rect(35,12,10,3,c);}
                else for(int x=-12;x<=12;x++){int y=10+Mathf.RoundToInt(x*x*.035f);Rect(40+x,y,1,3,c);}
            }
            if(showActionIndicator&&!preview&&s!=SparkState.Warning&&cinematic&&cinematic.IsPerforming){
                // Native action stage is authoritative; a progress motif is not a success claim.
                int phase=1;switch(cinematic.Stage){case SparkNativeWireCinematic.CableStage.PreGrip:case SparkNativeWireCinematic.CableStage.Grip:case SparkNativeWireCinematic.CableStage.GripClosure:phase=2;break;case SparkNativeWireCinematic.CableStage.GripVerified:case SparkNativeWireCinematic.CableStage.Lift:case SparkNativeWireCinematic.CableStage.Carrying:phase=3;break;case SparkNativeWireCinematic.CableStage.Aligning:case SparkNativeWireCinematic.CableStage.PreInsert:case SparkNativeWireCinematic.CableStage.Inserting:phase=4;break;case SparkNativeWireCinematic.CableStage.Attached:case SparkNativeWireCinematic.CableStage.Release:case SparkNativeWireCinematic.CableStage.Settling:phase=5;break;}
                for(int i=0;i<phase;i++)Rect(27+i*5,2,3,2,Cyan);
            }
            texture.SetPixels32(pixels);texture.Apply(false,false);display.GetPropertyBlock(block);block.SetTexture("_FaceTex",texture);block.SetFloat("_FaceReady",1);display.SetPropertyBlock(block);
        }
    }
}
