using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices;
using ProjectSpark.GlobalServices.Advertising;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeIdentity;
using ProjectSpark.AbsoluteV13;
using ProjectSpark.UIManagement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        static readonly Color Navy = new Color32(5,13,26,255), Tile = new Color32(17,36,56,255),
            Rim = new Color32(39,72,95,255), Ink = new Color32(3,25,37,255),
            Aqua = new Color32(65,234,249,255), Soft = new Color32(162,193,211,255),
            Snow = new Color32(240,249,255,255);
        RectTransform screen, cover, frame, sheet, launcher, bar;
        Vector2Int screenSize;
        Rect safeArea;
        Texture2D shade;
        TMP_Text stage, signal;
        Action cancel;
        Coroutine transition;
        const int W = 1200, H = 680;
        static RectTransform Box(Transform root, string id, float x,float y,float w,float h)
        {
            var t = (RectTransform)new GameObject(id,typeof(RectTransform)).transform;
            t.SetParent(root,false); t.anchorMin = t.anchorMax = t.pivot = new Vector2(0,1);
            t.anchoredPosition = new Vector2(x,-y); t.sizeDelta = new Vector2(w,h);
            return t;
        }
        static RectTransform Plate(Transform root,string id,float x,float y,float w,float h,Color color)
        {
            var t=Box(root,id,x,y,w,h);
            var graphic=t.gameObject.AddComponent<Image>(); graphic.color=color; graphic.raycastTarget=false;
            return t;
        }
        static TMP_Text TextAt(Transform root,string value,float x,float y,float w,float h,int size,Color color,
            bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
        {
            var label=Box(root,"Caption",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget=false; label.richText=false;
            label.fontSize=size; label.fontStyle=bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment=align; label.color=color; label.text=value;
            label.textWrappingMode=TextWrappingModes.Normal;
            label.enableAutoSizing=true; label.fontSizeMax=size; label.fontSizeMin=Mathf.Min(15,size);
            label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }
        static void Art(Transform root,Texture texture,float x,float y,float w,float h,bool crop=true)
        {
            if (!texture) return;
            var image=Box(root,"Artwork",x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=texture; image.raycastTarget=false;
            if (!crop) return;
            float ratio=w*texture.height/(h*texture.width);
            image.uvRect=ratio>1?new Rect(0,(1-1/ratio)/2,1,1/ratio):new Rect((1-ratio)/2,0,ratio,1);
        }
        static Button Key(Transform root,string label,float x,float y,float w,float h,Action action,bool primary=false)
        {
            var t=Plate(root,label,x,y,w,h,Color.white);
            var button=t.gameObject.AddComponent<Button>();
            var bg=t.GetComponent<Image>(); bg.raycastTarget=true;
            button.targetGraphic=bg;
            var colors=button.colors;
            colors.normalColor=primary?Aqua:Tile;
            colors.highlightedColor=colors.selectedColor=primary?new Color32(143,248,255,255):Rim;
            colors.pressedColor=new Color32(39,138,169,255);
            colors.disabledColor=new Color32(17,31,45,255);
            colors.fadeDuration=.09f; button.colors=colors;
            button.interactable=action!=null;
            if (action!=null) button.onClick.AddListener(()=>action());
            TextAt(t,label,6,1,w-12,h-2,19,action==null?Soft:primary?Ink:Snow,true,TextAlignmentOptions.Center);
            return button;
        }
        void CreateScreen()
        {
            screen=Box(transform,"Player shell",0,0,0,0);
            var canvas=screen.gameObject.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32000;
            screen.gameObject.AddComponent<GraphicRaycaster>();
            cover=Plate(screen,"Backdrop",0,0,0,0,Navy);
            cover.anchorMin=Vector2.zero; cover.anchorMax=Vector2.one;
            cover.GetComponent<Image>().raycastTarget=true;
            frame=Box(cover,"Safe area",0,0,W,H);
            frame.pivot=new Vector2(.5f,.5f);
            launcher=(RectTransform)Key(screen,"Hub",0,0,94,48,OpenHub).transform;
            launcher.gameObject.SetActive(false);
            shade=new Texture2D(64,1,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
            for (int i=0;i<64;i++)
            {
                Color color=Navy; color.a=1-Mathf.SmoothStep(0,1,i/63f); shade.SetPixel(i,0,color);
            }
            shade.Apply(false,true);
            Fit();
        }
        void Fit()
        {
            screenSize=new Vector2Int(Screen.width,Screen.height);
            safeArea=Screen.safeArea;
            Rect a=safeArea.width>0 && safeArea.height>0?safeArea:new Rect(0,0,Screen.width,Screen.height);
            float scale=Mathf.Min(a.width/W,a.height/H);
            frame.localScale=launcher.localScale=Vector3.one*scale;
            frame.anchoredPosition=new Vector2(a.center.x,a.center.y-Screen.height);
            launcher.anchoredPosition=new Vector2(a.xMin+8*scale,a.yMax-Screen.height-8*scale);
        }
        void Begin(Page next)
        {
            if (academySheet && sheet==academySheet) AcademySuspend();
            page=next; cancel=null;
            if (transition!=null) StopCoroutine(transition);
            if (sheet)
            {
                sheet.gameObject.SetActive(false);
                if(sheet!=academySheet) Destroy(sheet.gameObject);
            }
            if (AcademyReusePage(next))
            {
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
                return;
            }
            sheet=Box(frame,next.ToString(),0,0,W,H);
            transition=StartCoroutine(Reveal(sheet.gameObject.AddComponent<CanvasGroup>()));
            Art(sheet,brand,28,15,152,58,false);
            Plate(sheet,"Rule",30,88,W-60,1,Rim);
            Plate(sheet,"Accent",30,87,88,2,Aqua);
            signal=TextAt(sheet,"",928,16,236,28,15,Aqua,true,TextAlignmentOptions.MidlineRight);
            UpdateSignal();
            TextAt(sheet,Application.platform+"   /   v"+Application.version,892,44,272,24,15,Soft,false,TextAlignmentOptions.MidlineRight);
            if (next!=Page.Startup && next!=Page.Welcome && next!=Page.Loading && next!=Page.Error && next!=Page.Confirm)
            {
                if (levels)
                {
                    Tab("Home",Page.Home,210,Home);
                    Tab("Campaign",Page.Campaign,347,Campaign);
                    Tab("Awards",Page.Awards,484,Awards);
                    Tab("Profile",Page.Profile,621,Profile);
                    Tab("Settings",Page.Settings,758,Settings);
                }
                else Key(sheet,"Back",221,19,150,52,Return);
            }
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }
        void Tab(string label,Page target,int x,Action action)
        {
            Key(sheet,label,x,19,130,51,action);
            if (page==target) Plate(sheet,"Selected",x,68,130,3,Aqua);
        }
        void UpdateSignal() { if (signal) signal.text=Offline?"OFFLINE  /  LOCAL":"NETWORK AVAILABLE"; }
        IEnumerator Reveal(CanvasGroup group)
        {
            for (float t=0;t<.16f;t+=Time.unscaledDeltaTime)
            {
                group.alpha=Mathf.Lerp(.68f,1,t/.16f);
                group.transform.localPosition=Vector3.Lerp(new Vector3(-W*.5f,H*.5f-7,0),new Vector3(-W*.5f,H*.5f,0),t/.16f);
                yield return null;
            }
            group.alpha=1; ((RectTransform)group.transform).anchoredPosition=Vector2.zero;
        }
        Texture2D Banner(int number) => Resources.Load<Texture2D>("SparkAAAVisuals/PS-L"+number.ToString("D3")+"/Banner");
        void Hero(int number,int height)
        {
            Art(sheet,Banner(number)??Banner(1),448,108,722,height);
            Art(sheet,shade,448,108,244,height,false);
            Plate(sheet,"Signal",1165,108,5,44,Aqua);
        }
        void Title(string kicker,string title)
        {
            TextAt(sheet,kicker,34,110,1100,25,16,Aqua,true);
            TextAt(sheet,title,32,138,720,66,43,Snow,true);
        }
        void PresentIntro(string text,float fraction)
        {
            if (!stage || stage.transform.parent!=sheet)
            {
                Hero(1,488);
                TextAt(sheet,"SARABIX  INTERACTIVE",34,215,420,32,19,Aqua,true);
                TextAt(sheet,"BEYOND THE\nCIRCUIT",30,254,470,160,64,Snow,true);
                stage=TextAt(sheet,"",34,475,450,60,22,Snow);
                var track=Plate(sheet,"Progress",34,550,414,6,Rim);
                bar=Plate(track,"Completed",0,0,0,0,Aqua);
                bar.anchorMin=Vector2.zero;
                TextAt(sheet,"LAB TIP     Switch off the power supply before changing a wire.",34,612,1080,47,18,Soft);
            }
            stage.text=text; bar.anchorMax=new Vector2(fraction,1);
        }
        void Welcome()
        {
            Begin(Page.Welcome); Hero(1,480);
            TextAt(sheet,"SARABIX  INTERACTIVE",34,159,392,25,17,Aqua,true);
            TextAt(sheet,"Beyond the\nCircuit",30,194,455,148,64,Snow,true);
            TextAt(sheet,identity.CloudUid.Length>0?"Account connected. Campaign progress stays on this device.":
                "Play on this device. Your campaign progress is saved locally.",34,356,395,78,22,Soft);
            Key(sheet,"Enter laboratory",34,459,374,65,Enter,true);
            if (IsolationProbeAvailable)
                Key(sheet,"DEV: Empty scene test", 680, 604, 245, 54, IsolationEnterProbe);
            Key(sheet,"Account",34,540,180,54,Account);
            Key(sheet,"Privacy",228,540,180,54,Privacy);
            TextAt(sheet,identityAllowed?"Optional account available":"Local profile   /   No sign-in required",34,610,550,40,17,Soft);
            Key(sheet,"Terms of service",937,604,233,54,()=>Legal("terms-of-service"));
        }
        void Error(string reason,Action retry)
        {
            Begin(Page.Error); Title("SESSION  /  ATTENTION","Unable to continue");
            TextAt(sheet,reason,34,231,840,100,24,Soft);
            Key(sheet,"Try again",34,385,260,62,retry,true);
        }
        void Confirm(string title,string detail,string yes,Action approve,Action back)
        {
            Begin(Page.Confirm); cancel=back; Title("CONFIRMATION",title);
            TextAt(sheet,detail,34,217,775,106,25,Soft);
            Key(sheet,"Cancel",34,390,240,62,back);
            Key(sheet,yes,296,390,290,62,approve,true);
        }
    }
}
