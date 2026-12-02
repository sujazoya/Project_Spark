using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.AI;
namespace ProjectSpark.UniversalVFX.Native {
    [DisallowMultipleComponent]
    public sealed class SparkVFXAutoHUD : MonoBehaviour {
        public bool showStatus=true,showVoice=true;
        GameObject canvasRoot,voiceRoot;CanvasGroup statusGroup,voiceGroup;Image accent;Text label;SparkVFXVoiceBars bars;SparkCharacterAnimationController character;
        float until,amplitude;bool speaking;
        static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size){var g=new GameObject(name,typeof(RectTransform));var r=(RectTransform)g.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.anchoredPosition=position;r.sizeDelta=size;return r;}
        static Image Fill(RectTransform r,Color c){var image=r.gameObject.AddComponent<Image>();image.color=c;image.raycastTarget=false;return image;}
        void Ensure(){if(canvasRoot)return;canvasRoot=new GameObject("Spark VFX unobtrusive feedback",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));canvasRoot.transform.SetParent(transform,false);var canvas=canvasRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=25;var scale=canvasRoot.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.5f;
            var panel=Rect("Event notification",canvasRoot.transform,new Vector2(.5f,1),new Vector2(0,-66),new Vector2(336,38));statusGroup=panel.gameObject.AddComponent<CanvasGroup>();statusGroup.blocksRaycasts=false;statusGroup.interactable=false;statusGroup.alpha=0;
            Fill(panel,new Color(.025f,.045f,.055f,.84f));accent=Fill(Rect("Status accent",panel,new Vector2(0,.5f),new Vector2(2,0),new Vector2(3,34)),Color.cyan);
            var textRect=Rect("Message",panel,new Vector2(.5f,.5f),Vector2.zero,new Vector2(316,34));label=textRect.gameObject.AddComponent<Text>();label.raycastTarget=false;label.alignment=TextAnchor.MiddleCenter;label.fontSize=16;label.color=new Color(.9f,.96f,1f);label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var voice=Rect("Live voice waveform",canvasRoot.transform,new Vector2(.5f,0),new Vector2(0,42),new Vector2(160,26));voiceRoot=voice.gameObject;voiceGroup=voiceRoot.AddComponent<CanvasGroup>();voiceGroup.blocksRaycasts=false;voiceGroup.interactable=false;voiceGroup.alpha=0;bars=voiceRoot.AddComponent<SparkVFXVoiceBars>();bars.minHeight=2;bars.maxHeight=24;bars.bars=new RectTransform[19];for(int i=0;i<19;i++){var r=Rect("Voice bar "+i,voice,new Vector2(.5f,.5f),new Vector2((i-9)*7,0),new Vector2(3,2));Fill(r,new Color(.37f,.84f,.92f,.85f));bars.bars[i]=r;}
        }
        public void BindCharacter(SparkCharacterAnimationController value){if(character==value)return;character=value;SetVoice(0,false);}
        public void Notify(string message,Color color,float seconds=1.6f){if(!isActiveAndEnabled||!showStatus)return;Ensure();label.text=message;accent.color=color;until=Time.unscaledTime+Mathf.Clamp(seconds,.4f,4);}
        public void SetVoice(float value,bool active){amplitude=float.IsNaN(value)||float.IsInfinity(value)?0:Mathf.Clamp01(value);speaking=active;}
        void LateUpdate(){if(!canvasRoot&&!(showVoice&&speaking))return;Ensure();float dt=Time.unscaledDeltaTime;float goal=showStatus&&Time.unscaledTime<until?1:0;statusGroup.alpha=Mathf.MoveTowards(statusGroup.alpha,goal,dt*5);bool voice=showVoice&&speaking&&character&&character.isActiveAndEnabled;voiceGroup.alpha=Mathf.MoveTowards(voiceGroup.alpha,voice?1:0,dt*6);bars.SetAmplitude(voice?amplitude:0);}
        void OnDisable(){until=0;SetVoice(0,false);if(canvasRoot)canvasRoot.SetActive(false);}
        void OnEnable(){if(canvasRoot)canvasRoot.SetActive(true);}
    }
}
