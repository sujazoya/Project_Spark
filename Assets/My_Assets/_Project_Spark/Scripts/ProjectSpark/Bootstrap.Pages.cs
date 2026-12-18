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
        int offset, awardPage;
        bool milestones;
        void Count()
        {
            completed=0; total=0;
            foreach (int i in campaign)
            {
                if (progress.IsCompleted(i)) completed++;
                total+=progress.GetCompletionCount(i);
            }
        }
        void Home()
        {
            Begin(Page.Home);
            Count();
            var index=levels.ActiveLevelIndex;
            if (index < 0 || !CanPlay(index))
            {
                int p=campaign.FindIndex(i=>CanPlay(i) && !progress.IsCompleted(i));
                index=p>=0 ? campaign[p] : -1;
            }
            var level=index>=0?levels.GetLevel(index):null;
            Hero(level?level.LevelNumber:1,350);
            TextAt(sheet,level?"WORKBENCH    /    LEVEL "+level.LevelNumber.ToString("D3"):"CAMPAIGN",34,137,425,30,18,Aqua,true);
            TextAt(sheet,level?level.DisplayName:"Select a chapter",30,179,425,110,45,Snow,true);
            TextAt(sheet,Maintenance?"Laboratory temporarily unavailable":completed+" of "+campaign.Count+" campaign levels complete",34,305,425,36,20,Soft);
            Plate(sheet,"Progress",34,354,384,4,Rim);
            Plate(sheet,"Completed",34,354,384f*completed/campaign.Count,4,Aqua);
            Key(sheet,level && levels.ActiveLevelIndex==index?"Continue in lab":"Choose level",34,386,384,65,level?()=>Pick(index):Campaign,true);
            string[] ids={"tutorial","assistant","shop","inventory","camera"};
            string[] labels={"Tutorial","Spark Live","Parts shop","Inventory","Camera"};
            for(int n=0;n<ids.Length;n++)
            {
                string id=ids[n];
                var available=panels.Find(id) && !(id=="shop" && SparkV13RemoteClient.BlocksStore) && !Maintenance;
                Key(sheet,labels[n],34+n*230,493,214,66,available?()=>Native(id):null);
            }
            TextAt(sheet,"LOCAL PROFILE    /    Progress saved on this device",34,592,520,55,17,Soft);
            Key(sheet,"Account",571,591,185,55,Account);
            Key(sheet,"Privacy",770,591,185,55,Privacy);
            Key(sheet,"Help & support",969,591,193,55,()=>Legal("support"));
        }

        // AAA Academy Native V3 — MainMenu presentation only.
        // Native campaign/progression indices, Pick(), and the registered hub remain authoritative.
        private static readonly Color AcademyPanel = new Color32(10,23,34,255);
        private static readonly Color AcademyTile = new Color32(15,31,43,255);
        private static readonly Color AcademyGold = new Color32(255,186,72,255);
        private static readonly Color AcademyGreen = new Color32(99,231,174,255);
        private static readonly Color AcademyNeutral = new Color32(117,151,166,255);

        private const float AcademyRailX = 18, AcademyRailWidth = 230;
        private const float AcademyCenterX = 258, AcademyCenterWidth = 650;
        private const float AcademyBriefX = 918, AcademyBriefWidth = 264;
        private const float AcademyBodyY = 100, AcademyBodyHeight = 510;
        private const float AcademyStripWidth = 586;
        private const float AcademyTileWidth = 112, AcademyTileGap = 6;
        private const int AcademyPoolSize = 8, AcademyArtworkLimit = 3;

        private sealed class AcademyChapterSlot
        {
            public Button Button;
            public Image Border, Surface;
            public TMP_Text Number, Title, Progress;
        }

        private sealed class AcademyMissionSlot
        {
            public Button Button;
            public RectTransform Root;
            public Image Border, Surface;
            public RawImage Artwork;
            public TMP_Text Placeholder, Number, Title, State;
            public int Index = -1, LevelNumber, Position = -1;
        }

        private RectTransform academySheet, academyMissionContent, academyBriefContent;
        private ScrollRect academyChapterScroll, academyMissionScroll, academyBriefScroll;
        private LevelGamePlayManager academyManager;
        private TMP_Text academySignal, academyProgress, academyHeroNumber, academyHeroTitle, academyHeroStatus;
        private TMP_Text academyHeroPlaceholder, academyBriefTitle, academyAccess, academyDescription;
        private TMP_Text academyObjectiveTitle, academyObjectives, academyFooter, academyContinueLabel, academyPlayLabel;
        private TMP_Text academyLevelRange;
        private RectTransform academyProgressFill;
        private RawImage academyHeroArtwork;
        private Button academyContinue, academyPlay, academyPrevious, academyNext;
        private readonly List<AcademyChapterSlot> academyChapterRows = new();
        private readonly List<AcademyMissionSlot> academyMissionRows = new(AcademyPoolSize);
        private readonly List<int> academyMissionIndices = new();
        private readonly Dictionary<int,int> academyChapterOfIndex = new();
        private int[] academyChapterTotals = Array.Empty<int>(), academyChapterCompleted = Array.Empty<int>();
        private readonly Dictionary<int,Texture2D> academyResident = new();
        private readonly Dictionary<int,ResourceRequest> academyRequests = new();
        private readonly HashSet<int> academyMissing = new();
        private readonly List<int> academyScratch = new();
        private int academySelected = -1, academySelectedNumber, academyFirstVisible = -1, academyBriefIndex = -1;
        private int academyRangeStart=-1, academyRangeEnd=-1, academyRangeCount=-1;
        private int academyResume = -1, academyLastActive = int.MinValue, academyLastSatisfied = -1;
        private bool academyLastMaintenance, academyLastWorking, academyLastSwitching, academyBinding;
        private float academyArtworkDelay;

        void Campaign()
        {
            if (!levels || !progress || chapters.Count == 0 || campaign.Count == 0)
            {
                Error("No campaign levels are available.", Home);
                return;
            }
            if (page == Page.Campaign && academySheet && sheet == academySheet && academyManager == levels)
            {
                AcademyRefreshState();
                return;
            }
            if (academySheet && academyManager != levels) AcademyDiscard();
            Begin(Page.Campaign);
            if (!academySheet || academySheet != sheet) AcademyBuild();
            AcademyOpen();
        }

        // Called only by Bootstrap.Begin; this keeps a single cached, inactive campaign
        // sheet instead of destroying and recreating every card on each navigation.
        bool AcademyReusePage(Page next)
        {
            if (next != Page.Campaign || !academySheet || academyManager != levels) return false;
            sheet = academySheet;
            sheet.gameObject.SetActive(true);
            signal = academySignal;
            UpdateSignal();
            var group = sheet.GetComponent<CanvasGroup>();
            if (group)
            {
                group.alpha = 1;
                transition = StartCoroutine(Reveal(group));
            }
            return true;
        }

        private static void AcademyButtonColors(Button button)
        {
            var colors=button.colors;
            colors.normalColor=Color.white;
            colors.highlightedColor=colors.selectedColor=new Color32(222,248,255,255);
            colors.pressedColor=new Color32(170,195,205,255);
            colors.disabledColor=new Color32(125,140,150,200);
            colors.fadeDuration=.08f;
            button.colors=colors;
        }

        private static Button AcademyCardButton(RectTransform root,Action action)
        {
            var bg=root.GetComponent<Image>();
            bg.raycastTarget=true;
            var button=root.gameObject.AddComponent<Button>();
            button.targetGraphic=bg;
            AcademyButtonColors(button);
            button.onClick.AddListener(()=>action());
            return button;
        }

        private static RawImage AcademyRaw(Transform parent,float x,float y,float w,float h)
        {
            var image=Box(parent,"Shared Banner",x,y,w,h).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.enabled=false;
            return image;
        }

        private static void AcademySetArtwork(RawImage image,Texture2D texture)
        {
            if (!image) return;
            image.texture=texture;
            image.enabled=texture!=null;
            if (!texture) return;
            var rect=image.rectTransform.rect;
            // Reuse the real banner texture and crop proportionally, never stretch or clone it.
            float ratio=Mathf.Max(1,rect.width)*texture.height/(Mathf.Max(1,rect.height)*texture.width);
            image.uvRect=ratio>1?new Rect(0,(1-1/ratio)/2,1,1/ratio):new Rect((1-ratio)/2,0,ratio,1);
        }

        private static ScrollRect AcademyScroll(Transform root,string name,float x,float y,float w,float h,bool horizontal,out RectTransform content)
        {
            var holder=Plate(root,name,x,y,w,h,AcademyPanel);
            holder.GetComponent<Image>().raycastTarget=true;
            var viewport=Box(holder,"Viewport",0,0,w,h);
            viewport.gameObject.AddComponent<RectMask2D>();
            content=Box(viewport,"Content",0,0,w,h);
            var scroll=holder.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport;scroll.content=content;
            scroll.horizontal=horizontal;scroll.vertical=!horizontal;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.inertia=true;scroll.scrollSensitivity=24;
            return scroll;
        }

        private static TMP_Text AcademyFlowLabel(Transform root,string value,float width,int size,Color color,bool bold=false)
        {
            var label=TextAt(root,value,0,0,width,30,size,color,bold,TextAlignmentOptions.TopLeft);
            label.enableAutoSizing=false;
            label.fontSize=size;
            label.textWrappingMode=TextWrappingModes.Normal;
            label.overflowMode=TextOverflowModes.Overflow;
            return label;
        }

        private static float AcademyLayoutFlow(TMP_Text label,float top,float width)
        {
            float h=Mathf.Max(label.fontSize+4,Mathf.Ceil(label.GetPreferredValues(label.text,width,10000).y)+5);
            label.rectTransform.anchoredPosition=new Vector2(0,-top);
            label.rectTransform.sizeDelta=new Vector2(width,h);
            return top+h;
        }

        private void AcademyBuild()
        {
            academySheet=sheet;
            academySignal=signal;
            academyManager=levels;
            academyChapterRows.Clear();academyMissionRows.Clear();
            academyMissionIndices.Clear();
            academyChapterOfIndex.Clear();
            academyChapterTotals=new int[chapters.Count];
            academyChapterCompleted=new int[chapters.Count];
            foreach (int index in campaign)
            {
                var definition=levels.GetLevel(index);
                if(!definition)continue;
                int ci=chapters.IndexOf(levels.Campaign.FindChapter(definition));
                if(ci<0)continue;
                academyChapterOfIndex[index]=ci;
                academyChapterTotals[ci]++;
            }
            academyFirstVisible=-1;

            // Divisions rail. Created once, then reused across chapter and mission changes.
            var left=Plate(sheet,"Academy divisions",AcademyRailX,AcademyBodyY,AcademyRailWidth,AcademyBodyHeight,AcademyPanel);
            Plate(left,"Rail accent",0,0,AcademyRailWidth,2,Aqua);
            TextAt(left,"CAMPAIGN  /  DIVISIONS",11,6,208,20,15,Aqua,true);
            academyProgress=TextAt(left,"",11,27,208,19,13,Soft);
            var track=Plate(left,"Campaign progress",11,48,208,3,Rim);
            academyProgressFill=Plate(track,"Completion",0,0,0,3,Aqua);
            academyChapterScroll=AcademyScroll(left,"Chapter rail",7,57,216,447,false,out var chapterContent);
            const float rowHeight=31f,rowStep=34f;
            chapterContent.sizeDelta=new Vector2(216,Mathf.Max(447,chapters.Count*rowStep));
            for(int i=0;i<chapters.Count;i++)
            {
                int chapterIndex=i;
                var root=Plate(chapterContent,"Division "+(i+1),0,i*rowStep,216,rowHeight,Rim);
                var surface=Plate(root,"Division surface",1,1,214,rowHeight-2,AcademyTile);
                var item=new AcademyChapterSlot
                {
                    Button=AcademyCardButton(root,()=>AcademyChangeChapter(chapterIndex)),
                    Border=root.GetComponent<Image>(),Surface=surface.GetComponent<Image>(),
                    Number=TextAt(root,"",6,0,24,rowHeight,13,Aqua,true,TextAlignmentOptions.Center),
                    Title=TextAt(root,"",34,1,145,rowHeight-2,14,Snow,true),
                    Progress=TextAt(root,"",180,1,32,rowHeight-2,11,Soft,false,TextAlignmentOptions.MidlineRight)
                };
                item.Title.fontSizeMin=11;
                academyChapterRows.Add(item);
            }

            // Green region: one large selected-level showcase, existing Banner only.
            var center=Plate(sheet,"Selected mission and strip",AcademyCenterX,AcademyBodyY,AcademyCenterWidth,AcademyBodyHeight,AcademyPanel);
            var stagePanel=Plate(center,"Large selected mission preview",0,0,AcademyCenterWidth,412,Rim);
            Plate(stagePanel,"Preview backing",2,2,AcademyCenterWidth-4,408,AcademyTile);
            academyHeroArtwork=AcademyRaw(stagePanel,3,3,AcademyCenterWidth-6,406);
            academyHeroPlaceholder=TextAt(stagePanel,"Preview unavailable",25,135,600,70,26,AcademyNeutral,true,TextAlignmentOptions.Center);
            var caption=Plate(stagePanel,"Selected mission caption",3,345,AcademyCenterWidth-6,64,new Color32(4,14,22,232));
            Plate(caption,"Selection rail",0,0,4,64,AcademyGold);
            academyHeroNumber=TextAt(caption,"",13,4,425,22,15,Aqua,true);
            academyHeroStatus=TextAt(caption,"",443,4,186,22,14,Soft,true,TextAlignmentOptions.MidlineRight);
            academyHeroTitle=TextAt(caption,"",12,23,620,38,29,Snow,true);

            // Orange region: one horizontal viewport and exactly eight recycled tile slots.
            var strip=Plate(center,"Single horizontal level selector",0,420,AcademyCenterWidth,90,AcademyPanel);
            academyPrevious=Key(strip,"<",1,22,28,47,()=>AcademyStep(-1));
            academyNext=Key(strip,">",621,22,28,47,()=>AcademyStep(1));
            academyLevelRange=TextAt(strip,"",1,0,648,15,11,Soft,false,TextAlignmentOptions.Center);
            academyMissionScroll=AcademyScroll(strip,"Level carousel",32,16,AcademyStripWidth,74,true,out academyMissionContent);
            academyMissionContent.sizeDelta=new Vector2(AcademyStripWidth,74);
            for(int i=0;i<AcademyPoolSize;i++)
            {
                var root=Plate(academyMissionContent,"Mission slot "+(i+1),0,0,AcademyTileWidth,72,Rim);
                var surface=Plate(root,"Mission surface",1,1,AcademyTileWidth-2,70,AcademyTile);
                var item=new AcademyMissionSlot{Root=root,Border=root.GetComponent<Image>(),Surface=surface.GetComponent<Image>()};
                item.Button=AcademyCardButton(root,()=>{if(item.Index>=0)AcademySelect(item.Index,true);});
                item.Artwork=AcademyRaw(root,3,3,43,66);
                item.Placeholder=TextAt(root,"",4,4,41,64,11,AcademyNeutral,true,TextAlignmentOptions.Center);
                item.Number=TextAt(root,"",49,3,59,15,12,Aqua,true);
                item.Title=TextAt(root,"",49,18,59,35,13,Snow,true);
                item.State=TextAt(root,"",49,53,59,15,10,Soft,true);
                item.Title.fontSizeMin=10;
                root.gameObject.SetActive(false);
                academyMissionRows.Add(item);
            }
            academyMissionScroll.onValueChanged.AddListener(_=>AcademyBindVisible(false));

            // Real mission briefing; the body grows inside a single vertically scrollable content rect.
            var right=Plate(sheet,"Mission briefing",AcademyBriefX,AcademyBodyY,AcademyBriefWidth,AcademyBodyHeight,AcademyPanel);
            Plate(right,"Brief accent",0,0,AcademyBriefWidth,2,Aqua);
            TextAt(right,"MISSION BRIEFING",11,7,242,22,15,Aqua,true);
            academyBriefTitle=TextAt(right,"",11,30,242,62,25,Snow,true);
            var statusPlate=Plate(right,"Mission access",9,96,246,30,AcademyTile);
            academyAccess=TextAt(statusPlate,"",7,1,232,28,15,Aqua,true);
            academyBriefScroll=AcademyScroll(right,"Mission objectives",10,137,244,363,false,out academyBriefContent);
            academyDescription=AcademyFlowLabel(academyBriefContent,"",236,16,Snow);
            academyObjectiveTitle=AcademyFlowLabel(academyBriefContent,"OBJECTIVES",236,15,Aqua,true);
            academyObjectives=AcademyFlowLabel(academyBriefContent,"",236,15,Snow);

            // Existing Pick() and GatePick remain the only native launch path.
            Plate(sheet,"Academy action rail",18,618,1164,1,Rim);
            academyContinue=Key(sheet,"CONTINUE CAMPAIGN",18,628,294,43,AcademyContinue);
            academyContinueLabel=academyContinue.GetComponentInChildren<TMP_Text>();
            academyFooter=TextAt(sheet,"",324,624,410,48,15,Soft,false,TextAlignmentOptions.Center);
            academyPlay=Key(sheet,"PLAY LEVEL",746,628,436,43,AcademyLaunchSelected,true);
            academyPlayLabel=academyPlay.GetComponentInChildren<TMP_Text>();
            var colors=academyPlay.colors;
            colors.normalColor=AcademyGold;
            colors.highlightedColor=colors.selectedColor=new Color32(255,218,136,255);
            colors.pressedColor=new Color32(237,154,41,255);
            colors.disabledColor=new Color32(28,44,55,255);
            academyPlay.colors=colors;
            Debug.Log("[Spark Academy V3] MainMenu campaign sheet built; "+academyChapterRows.Count+" chapter rows, "+academyMissionRows.Count+" reusable mission slots.",this);
        }

        private void AcademyOpen()
        {
            if (!academySheet || !levels || !progress) return;
            int candidate=academySelected;
            if (!campaign.Contains(candidate))
            {
                candidate=levels.ActiveLevelIndex;
                if (!campaign.Contains(candidate))
                {
                    candidate=progress.GetFirstIncompleteLevel();
                    if (!campaign.Contains(candidate)) candidate=campaign[0];
                }
            }
            var section=levels.Campaign.FindChapter(levels.GetLevel(candidate));
            int chapterIndex=chapters.IndexOf(section);
            if(chapterIndex<0)chapterIndex=Mathf.Clamp(chapter,0,chapters.Count-1);
            AcademyBindChapter(chapterIndex,candidate);
        }

        private void AcademyChangeChapter(int index)
        {
            if (index<0 || index>=chapters.Count || page!=Page.Campaign) return;
            AcademyBindChapter(index,-1);
        }

        private void AcademyBindChapter(int index,int preferred)
        {
            chapter=Mathf.Clamp(index,0,chapters.Count-1);
            academyMissionIndices.Clear();
            int recommended=-1,firstAvailable=-1;
            foreach(int i in campaign)
            {
                var level=levels.GetLevel(i);
                if(!level||!academyChapterOfIndex.TryGetValue(i,out int ci)||ci!=chapter)continue;
                academyMissionIndices.Add(i);
                if(CanPlay(i))
                {
                    if(firstAvailable<0)firstAvailable=i;
                    if(recommended<0 && !progress.IsCompleted(i))recommended=i;
                }
            }
            academyBinding=true;
            academyMissionScroll.StopMovement();
            academyMissionContent.sizeDelta=new Vector2(Mathf.Max(AcademyStripWidth,
                academyMissionIndices.Count*(AcademyTileWidth+AcademyTileGap)-AcademyTileGap),74);
            academyMissionContent.anchoredPosition=Vector2.zero;
            academyFirstVisible=-1;
            academyBinding=false;
            academySelected=academyMissionIndices.Contains(preferred)?preferred:
                recommended>=0?recommended:firstAvailable>=0?firstAvailable:
                academyMissionIndices.Count>0?academyMissionIndices[0]:-1;
            AcademyRefreshState();
            AcademyRevealSelected();
            AcademyRevealChapter();
        }

        private void AcademyRevealChapter()
        {
            var content=academyChapterScroll.content;
            float max=Mathf.Max(0,content.rect.height-academyChapterScroll.viewport.rect.height);
            float y=Mathf.Clamp(chapter*34f-34f,0,max);
            academyChapterScroll.StopMovement();
            content.anchoredPosition=new Vector2(0,y);
        }

        private void AcademySelect(int index,bool reveal)
        {
            if(page!=Page.Campaign || !academyMissionIndices.Contains(index))return;
            academySelected=index;
            AcademyRefreshState();
            if(reveal)AcademyRevealSelected();
        }

        private void AcademyStep(int delta)
        {
            int position=academyMissionIndices.IndexOf(academySelected);
            int target=position+delta;
            if(position<0||target<0||target>=academyMissionIndices.Count)return;
            AcademySelect(academyMissionIndices[target],true);
        }

        private void AcademyRevealSelected()
        {
            int position=academyMissionIndices.IndexOf(academySelected);
            if(position<0)return;
            var view=academyMissionScroll;
            view.StopMovement();
            float width=AcademyStripWidth;
            float max=Mathf.Max(0,academyMissionContent.rect.width-width);
            float target=Mathf.Clamp(position*(AcademyTileWidth+AcademyTileGap)+AcademyTileWidth*.5f-width*.5f,0,max);
            academyMissionContent.anchoredPosition=new Vector2(-target,0);
            AcademyBindVisible(true);
        }

        private void AcademyBindVisible(bool force)
        {
            if(academyBinding||!academySheet||sheet!=academySheet||page!=Page.Campaign||!levels||!progress)return;
            float step=AcademyTileWidth+AcademyTileGap;
            float stripOffset=Mathf.Max(0,-academyMissionContent.anchoredPosition.x);
            int firstVisible=Mathf.FloorToInt(stripOffset/step);
            int first=Mathf.Max(0,firstVisible-1);
            if(!force&&first==academyFirstVisible){AcademyUpdateLevelRange(stripOffset,step);return;}
            academyFirstVisible=first;
            for(int i=0;i<academyMissionRows.Count;i++)
            {
                var item=academyMissionRows[i];
                int position=first+i;
                if(position>=academyMissionIndices.Count)
                {
                    item.Index=-1;item.LevelNumber=0;item.Position=-1;
                    AcademySetArtwork(item.Artwork,null);
                    item.Root.gameObject.SetActive(false);
                    continue;
                }
                int index=academyMissionIndices[position];
                var level=levels.GetLevel(index);
                if(!level)
                {
                    item.Index=-1;item.LevelNumber=0;item.Position=-1;
                    AcademySetArtwork(item.Artwork,null);
                    item.Root.gameObject.SetActive(false);
                    continue;
                }
                item.Root.anchoredPosition=new Vector2(position*step,0);
                if(item.Index!=index||item.LevelNumber!=level.LevelNumber)AcademySetArtwork(item.Artwork,null);
                item.Index=index;item.LevelNumber=level.LevelNumber;item.Position=position;
                item.Root.gameObject.SetActive(true);
                bool selected=index==academySelected;
                item.Border.color=selected?AcademyGold:Rim;
                item.Surface.color=selected?new Color32(45,41,28,255):AcademyTile;
                item.Number.color=selected?AcademyGold:Aqua;
                item.Number.text=level.LevelNumber.ToString("D3");
                item.Title.text=level.DisplayName;
                item.State.text=AcademyState(index,out Color stateColor);
                item.State.color=stateColor;
                item.Placeholder.text=level.LevelNumber.ToString("D3");
                AcademyApplyTileArtwork(item);
            }
            AcademyUpdateLevelRange(stripOffset,step);
            AcademyTrimArtwork();
        }

        private void AcademyUpdateLevelRange(float stripOffset,float step)
        {
            int shownStart=academyMissionIndices.Count==0?0:Mathf.Clamp(Mathf.FloorToInt(stripOffset/step)+1,1,academyMissionIndices.Count);
            int shownEnd=Mathf.Min(academyMissionIndices.Count,Mathf.CeilToInt((stripOffset+AcademyStripWidth)/step));
            if(shownStart==academyRangeStart&&shownEnd==academyRangeEnd&&academyRangeCount==academyMissionIndices.Count)return;
            academyRangeStart=shownStart;academyRangeEnd=shownEnd;academyRangeCount=academyMissionIndices.Count;
            string value=academyMissionIndices.Count==0?"NO LEVELS":"LEVELS "+shownStart+"–"+shownEnd+"  /  "+academyMissionIndices.Count;
            if(academyLevelRange.text!=value)academyLevelRange.text=value;
        }

        private string AcademyState(int index,out Color color)
        {
            if(progress.IsCompleted(index)){color=AcademyGreen;return "Complete";}
            if(Maintenance){color=AcademyNeutral;return "Unavailable";}
            if(!CanPlay(index)){color=AcademyNeutral;return "Locked";}
            if(Loaded(index)){color=Aqua;return "In play";}
            color=Aqua;return "Available";
        }

        private void AcademyRefreshState()
        {
            if(!academySheet||sheet!=academySheet||page!=Page.Campaign||!levels||!progress)return;
            Count();
            academyProgress.text=chapters.Count+" divisions  /  "+completed+" of "+campaign.Count+" complete";
            academyProgressFill.sizeDelta=new Vector2(campaign.Count>0?208f*completed/campaign.Count:0,3);
            // Refresh counts in one linear pass using the native chapter mapping.
            Array.Clear(academyChapterCompleted,0,academyChapterCompleted.Length);
            foreach(int index in campaign)
                if(progress.IsCompleted(index)&&academyChapterOfIndex.TryGetValue(index,out int ci))
                    academyChapterCompleted[ci]++;
            for(int i=0;i<academyChapterRows.Count && i<chapters.Count;i++)
            {
                var item=academyChapterRows[i];
                var section=chapters[i];
                int count=academyChapterTotals[i],done=academyChapterCompleted[i];
                bool active=i==chapter;
                item.Border.color=active?AcademyGold:Rim;
                item.Surface.color=active?new Color32(43,39,28,255):AcademyTile;
                item.Number.color=active?AcademyGold:Aqua;
                item.Number.text=section.ChapterNumber.ToString("D2");
                item.Title.text=section.DisplayName;
                item.Progress.text=done+"/"+count;
                item.Progress.color=count>0&&count==done?AcademyGreen:Soft;
            }
            AcademyBindVisible(true);
            AcademyBrief();
            AcademyFooterActions();
            academyLastActive=levels.ActiveLevelIndex;academyLastSatisfied=levels.SatisfiedTargetCount;
            academyLastMaintenance=Maintenance;academyLastWorking=Working;academyLastSwitching=switchingLevel;
        }

        private void AcademyBrief()
        {
            var level=levels.GetLevel(academySelected);
            bool has=level!=null;
            int number=has?level.LevelNumber:0;
            if(number!=academySelectedNumber)AcademySetArtwork(academyHeroArtwork,null);
            academySelectedNumber=number;
            academyHeroNumber.text=has?"LEVEL "+number.ToString("D3")+"  /  "+chapters[chapter].DisplayName:"SELECT LEVEL";
            academyHeroTitle.text=has?level.DisplayName:"No level selected";
            academyBriefTitle.text=has?level.DisplayName:"Select a mission";
            string state="Unavailable";
            Color actualState=AcademyNeutral;
            if(has)state=AcademyState(academySelected,out actualState);
            academyHeroStatus.text=state;academyHeroStatus.color=actualState;
            academyAccess.text=has&&Loaded(academySelected)?state+"  /  "+levels.SatisfiedTargetCount+" of "+level.TargetCount+" targets":state;
            academyAccess.color=actualState;
            academyDescription.text=has?level.Description??string.Empty:string.Empty;
            var sb=new System.Text.StringBuilder();
            int count=0;
            if(has&&level.Targets!=null)
                foreach(var target in level.Targets)
                {
                    if(target==null)continue;
                    string title=string.IsNullOrWhiteSpace(target.DisplayName)?target.TargetId:target.DisplayName;
                    if(count>0)sb.AppendLine().AppendLine();
                    sb.Append((++count).ToString("D2")).Append("  ").Append(title);
                    if(!string.IsNullOrWhiteSpace(target.Description)&&target.Description.Trim()!=title)
                        sb.AppendLine().Append(target.Description.Trim());
                }
            academyObjectiveTitle.text="OBJECTIVES  /  "+count.ToString("D2");
            academyObjectives.text=count>0?sb.ToString():"No authored objectives";
            float top=AcademyLayoutFlow(academyDescription,0,236)+12;
            top=AcademyLayoutFlow(academyObjectiveTitle,top,236)+5;
            top=AcademyLayoutFlow(academyObjectives,top,236)+8;
            bool changed=academyBriefIndex!=academySelected;
            academyBriefIndex=academySelected;
            float previousY=academyBriefContent.anchoredPosition.y;
            float height=Mathf.Max(363,top);
            academyBriefContent.sizeDelta=new Vector2(244,height);
            if(changed||previousY>height-363)
            {
                academyBriefScroll.StopMovement();
                academyBriefContent.anchoredPosition=new Vector2(0,changed?0:Mathf.Clamp(previousY,0,height-363));
            }
            AcademyApplyHeroArtwork();
            AcademyTrimArtwork();
        }

        private void AcademyFooterActions()
        {
            var level=levels.GetLevel(academySelected);
            bool can=level&&CanPlay(academySelected)&&!Working&&!switchingLevel;
            academyResume=progress.GetFirstIncompleteLevel();
            if(!campaign.Contains(academyResume))academyResume=-1;
            bool resume=academyResume>=0&&CanPlay(academyResume)&&!Working&&!switchingLevel;
            academyContinue.interactable=resume;
            academyContinueLabel.text=academyResume>=0?"CONTINUE  /  "+levels.GetLevel(academyResume).LevelNumber.ToString("D3"):
                completed==campaign.Count?"CAMPAIGN COMPLETE":"NO AVAILABLE RESUME";
            academyPlay.interactable=can;
            academyPlayLabel.color=can?Ink:Soft;
            academyPlayLabel.text=!level?"SELECT LEVEL":Maintenance?"LAB UNAVAILABLE":!CanPlay(academySelected)?"LEVEL LOCKED":
                Loaded(academySelected)?"RETURN TO LEVEL "+level.LevelNumber.ToString("D3"):"PLAY LEVEL "+level.LevelNumber.ToString("D3");
            academyFooter.text=Maintenance?"Laboratory temporarily unavailable":Working||switchingLevel?"Finish the active operation first":
                !level?"Choose a mission":!CanPlay(academySelected)?"Complete required previous lessons to unlock":"Preview ready  /  "+level.TargetCount+" targets"+(levels.ChapterAccess?"  /  "+levels.ChapterAccess.ActiveMode:"");
            int pos=academyMissionIndices.IndexOf(academySelected);
            academyPrevious.interactable=pos>0;
            academyNext.interactable=pos>=0&&pos+1<academyMissionIndices.Count;
        }

        private void AcademyContinue()
        {
            if(page==Page.Campaign&&academyResume>=0&&CanPlay(academyResume)&&!Working&&!switchingLevel)Pick(academyResume);
        }

        private void AcademyLaunchSelected()
        {
            if(page==Page.Campaign&&academySelected>=0&&CanPlay(academySelected)&&!Working&&!switchingLevel)Pick(academySelected);
        }

        private bool AcademyWants(int levelNumber)
        {
            if(levelNumber<=0||page!=Page.Campaign||!academySheet||sheet!=academySheet||!cover||!cover.gameObject.activeInHierarchy||Time.unscaledTime<academyArtworkDelay)return false;
            if(levelNumber==academySelectedNumber)return true;
            foreach(var row in academyMissionRows)
                if(row.Index>=0&&row.LevelNumber==levelNumber&&row.Root.gameObject.activeSelf)return true;
            return false;
        }

        private void AcademyApplyTileArtwork(AcademyMissionSlot item)
        {
            academyResident.TryGetValue(item.LevelNumber,out var tex);
            AcademySetArtwork(item.Artwork,tex);
            item.Placeholder.gameObject.SetActive(!tex);
        }

        private void AcademyApplyHeroArtwork()
        {
            academyResident.TryGetValue(academySelectedNumber,out var tex);
            AcademySetArtwork(academyHeroArtwork,tex);
            academyHeroPlaceholder.gameObject.SetActive(!tex);
            academyHeroPlaceholder.text=academySelectedNumber<=0?"Select a level":
                academyMissing.Contains(academySelectedNumber)?"No Banner available":"Loading selected level preview";
        }

        private void AcademyTrimArtwork()
        {
            if(academyResident.Count==0)return;
            academyScratch.Clear();
            foreach(var item in academyResident)if(!AcademyWants(item.Key))academyScratch.Add(item.Key);
            foreach(int key in academyScratch)academyResident.Remove(key);
            academyScratch.Clear();
        }

        private void AcademyCollectArtwork()
        {
            if(academyRequests.Count==0)return;
            academyScratch.Clear();
            bool changed=false;
            foreach(var item in academyRequests)
            {
                if(!item.Value.isDone)continue;
                academyScratch.Add(item.Key);
                var texture=item.Value.asset as Texture2D;
                if(!texture)academyMissing.Add(item.Key);
                else if(AcademyWants(item.Key))academyResident[item.Key]=texture;
                changed=true;
            }
            foreach(int key in academyScratch)academyRequests.Remove(key);
            academyScratch.Clear();
            if(!changed||page!=Page.Campaign||!academySheet||sheet!=academySheet||!cover||!cover.gameObject.activeInHierarchy)return;
            AcademyApplyHeroArtwork();
            foreach(var item in academyMissionRows)if(item.Index>=0)AcademyApplyTileArtwork(item);
        }

        private bool AcademyQueueArtwork(int number)
        {
            if(number<=0||academyResident.ContainsKey(number)||academyMissing.Contains(number)||
                academyRequests.ContainsKey(number)||academyRequests.Count>=AcademyArtworkLimit||!AcademyWants(number))return false;
            academyRequests[number]=Resources.LoadAsync<Texture2D>("SparkAAAVisuals/PS-L"+number.ToString("D3")+"/Banner");
            return true;
        }

        private void AcademyTick()
        {
            AcademyCollectArtwork();
            if(page!=Page.Campaign||!academySheet||sheet!=academySheet||!cover||!cover.gameObject.activeInHierarchy||!levels||!progress)return;
            if(academyLastActive!=levels.ActiveLevelIndex||academyLastSatisfied!=levels.SatisfiedTargetCount||
                academyLastMaintenance!=Maintenance||academyLastWorking!=Working||academyLastSwitching!=switchingLevel)
                AcademyRefreshState();
            if(Time.unscaledTime<academyArtworkDelay||academyRequests.Count>=AcademyArtworkLimit)return;
            // At most one new request per frame; selected hero always wins admission.
            if(AcademyQueueArtwork(academySelectedNumber))return;
            foreach(var item in academyMissionRows)
                if(item.Index>=0&&AcademyQueueArtwork(item.LevelNumber))return;
        }

        private void AcademySuspend()
        {
            if(!academySheet)return;
            if(academyMissionScroll)academyMissionScroll.StopMovement();
            if(academyChapterScroll)academyChapterScroll.StopMovement();
            if(academyBriefScroll)academyBriefScroll.StopMovement();
            AcademySetArtwork(academyHeroArtwork,null);
            foreach(var item in academyMissionRows)AcademySetArtwork(item.Artwork,null);
            // Release only this view's references. Never unload a shared native Banner
            // asset that might still be used by the in-game Academy or the hub.
            academyResident.Clear();
        }

        private void AcademyDiscard()
        {
            AcademySuspend();
            if(academySheet)
            {
                var old=academySheet;
                academySheet=null;
                if(sheet==old)sheet=null;
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            academyManager=null;academySignal=null;
            academyChapterRows.Clear();academyMissionRows.Clear();academyMissionIndices.Clear();
            academyChapterOfIndex.Clear();academyChapterTotals=Array.Empty<int>();academyChapterCompleted=Array.Empty<int>();
            academyFirstVisible=-1;academyBriefIndex=-1;academyRangeStart=academyRangeEnd=academyRangeCount=-1;academySelectedNumber=0;academySelected=-1;academyResume=-1;
            academyHeroArtwork=null;academyMissionContent=null;academyBriefContent=null;academyProgressFill=null;
            academyChapterScroll=academyMissionScroll=academyBriefScroll=null;
            academyProgress=academyHeroNumber=academyHeroTitle=academyHeroStatus=null;
            academyHeroPlaceholder=academyBriefTitle=academyAccess=academyDescription=null;
            academyObjectiveTitle=academyObjectives=academyFooter=academyContinueLabel=academyPlayLabel=null;
            academyLevelRange=null;academyContinue=academyPlay=academyPrevious=academyNext=null;
        }

        private void AcademyLowMemory()
        {
            // Hidden page cache may be released. If open, keep text/navigation and
            // shed artwork references temporarily without destroying the view.
            if(!academySheet)return;
            if(page!=Page.Campaign||sheet!=academySheet||!cover||!cover.gameObject.activeInHierarchy)AcademyDiscard();
            else
            {
                AcademySuspend();
                academyArtworkDelay=Time.unscaledTime+2f;
                AcademyApplyHeroArtwork();
                foreach(var item in academyMissionRows)if(item.Index>=0)AcademyApplyTileArtwork(item);
            }
        }

        string AccountLabel => string.IsNullOrEmpty(identity.CloudUid)?"Local player":identity.IsAnonymous?"Cloud guest":"Connected account";
        void Profile()
        {
            Begin(Page.Profile); Count();
            Hero(levels.ActiveLevel?levels.ActiveLevel.LevelNumber:1,365);
            TextAt(sheet,"PROFILE    /    DEVICE ONLY",34,139,402,40,17,Aqua,true);
            TextAt(sheet,AccountLabel,31,192,425,77,43,Snow,true);
            string local=identity.LocalGuestId;
            TextAt(sheet,"Device profile    "+local.Substring(local.Length-6).ToUpperInvariant(),34,282,390,44,21,Soft);
            TextAt(sheet,"Campaign progress is stored locally. Cloud save is unavailable.",34,337,386,96,21,Snow);
            Stat(34,"Levels completed",completed+" / "+campaign.Count);
            Stat(418,"Total completions",total.ToString());
            Key(sheet,"Account",802,510,360,58,Account);
            Key(sheet,"View awards",802,581,360,58,Awards);
        }
        void Stat(int x,string label,string value)
        {
            var card=Plate(sheet,label,x,510,365,129,Tile);
            TextAt(card,label,20,10,320,38,19,Soft);
            TextAt(card,value,20,52,320,60,35,Aqua,true);
        }
        static readonly int[] MilestoneCounts={1,5,10,25,50,75,100,130};
        void Awards()
        {
            Begin(Page.Awards); Count();
            Title("LOCAL PROGRESS    /    SYNC UNAVAILABLE",milestones?"Engineering milestones":"Campaign awards");
            Key(sheet,milestones?"Level awards":"Milestones",886,129,275,60,()=>{milestones=!milestones;awardPage=0;Awards();});
            int n=milestones?MilestoneCounts.Length:campaign.Count;
            for(int i=0;i<6 && i+awardPage<n;i++)
            {
                int position=i+awardPage;
                int index=milestones?-1:campaign[position];
                var level=milestones?null:levels.GetLevel(index);
                int number=milestones?MilestoneCounts[position]:level.LevelNumber;
                string key=(milestones?"milestone_":"level_")+number.ToString("D3");
                bool mapped=resources!=null && resources.TryGetAchievement(key,out _);
                bool done=milestones?completed>=number:progress.IsCompleted(index);
                var row=Plate(sheet,key,34+572*(i%2),218+118*(i/2),556,105,Tile);
                Plate(row,"Status",0,0,4,105,done?Aqua:Rim);
                TextAt(row,milestones?"Complete "+number+" level"+(number==1?"":"s"):number.ToString("D3")+"   "+level.DisplayName,20,11,512,42,22,Snow,true);
                string detail=milestones?Math.Min(number,completed)+" / "+number:"Complete the official objectives";
                TextAt(row,detail+"    /    "+(done?"Local goal met":"Locked")+(mapped?"":"   (local only)"),20,54,519,39,17,Soft);
            }
            TextAt(sheet,"Local goals do not grant Google Play awards or certification.",34,583,680,58,18,Soft);
            Key(sheet,"Previous",750,583,190,58,awardPage>0?()=>{awardPage-=6;Awards();}:null);
            Key(sheet,"Next",957,583,190,58,awardPage+6<n?()=>{awardPage+=6;Awards();}:null);
        }
        const string Pref="ProjectSpark.Player.";
        ProjectSpark.AI.SparkAIVoiceController voice;
        bool originalVoice;
        float originalVolume;
        int originalQuality,originalRate;
        bool captured;
        void ApplyPreferences()
        {
            if (!captured)
            {
                originalRate=Application.targetFrameRate; originalVolume=AudioListener.volume;
                originalQuality=QualitySettings.GetQualityLevel(); captured=true;
            }
            int tier=PlayerPrefs.GetInt(Pref+"Quality",originalQuality);
            if(tier>=0 && tier<QualitySettings.names.Length && tier!=QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(tier);
            ApplyGateSettings();
            float volume=PlayerPrefs.GetFloat(Pref+"Audio",originalVolume);
            AudioListener.volume=!float.IsNaN(volume) && !float.IsInfinity(volume)?Mathf.Clamp01(volume):originalVolume;
            int fps=PlayerPrefs.GetInt(Pref+"FPS",originalRate);
            Application.targetFrameRate=fps==30 || fps==60 ? fps:originalRate;
        }
        void Settings()
        {
            Begin(Page.Settings); Title("PREFERENCES    /    THIS DEVICE","Settings");
            void Set(string name,int value) { PlayerPrefs.SetInt(Pref+name,value); PlayerPrefs.Save(); ApplyPreferences(); Settings(); }
            void Volume(float step) { PlayerPrefs.SetFloat(Pref+"Audio",Mathf.Clamp01(AudioListener.volume+step)); PlayerPrefs.Save(); ApplyPreferences(); Settings(); }
            void Row(int y,string label,string value)
            {
                Plate(sheet,label,34,y,1128,79,Tile);
                TextAt(sheet,label,56,y+10,284,58,22,Snow,true);
                TextAt(sheet,value,360,y+10,270,58,21,Aqua);
            }
            string[] names=QualitySettings.names;
            if (voice) Key(sheet,voice.VoiceEnabled?"Tutorial voice on":"Tutorial voice off",872,130,290,58,()=>{
                voice.SetVoiceEnabled(!voice.VoiceEnabled);
                PlayerPrefs.SetInt(Pref+"TutorialVoice",voice.VoiceEnabled?1:0);
                PlayerPrefs.Save(); Settings();
            });
            int q=QualitySettings.GetQualityLevel(), fps=Application.targetFrameRate;
            Row(213,"Graphics",names[q]);
            Key(sheet,"Change preset",768,223,371,59,names.Length>1?()=>Set("Quality",(q+1)%names.Length):null);
            Row(305,"Frame limit",fps<=0?"System default":fps+" FPS");
            Key(sheet,"30 FPS",768,315,178,59,()=>Set("FPS",30),fps==30);
            Key(sheet,"60 FPS",961,315,178,59,()=>Set("FPS",60),fps==60);
            Row(397,"Master audio",Mathf.RoundToInt(AudioListener.volume*100)+"%");
            Key(sheet,"Quieter",768,407,178,59,()=>Volume(-.1f));
            Key(sheet,"Louder",961,407,178,59,()=>Volume(.1f));
            Key(sheet,"Restore defaults",34,514,263,62,()=>Confirm("Restore settings?","Reset graphics, frame limit, voice and audio for this device. Your campaign will stay intact.","Restore",()=>{
                foreach(string k in new[]{"Quality","FPS","Audio","TutorialVoice","GateSound","GateMotion"}) PlayerPrefs.DeleteKey(Pref+k);
                if(voice) voice.SetVoiceEnabled(originalVoice);
                PlayerPrefs.Save(); ApplyPreferences(); Settings();
            },Settings));
            Key(sheet,"Privacy",319,514,258,62,Privacy);
            Key(sheet,"Account",598,514,258,62,Account);
            Key(sheet,"Help & support",878,514,284,62,()=>Legal("support"));
            bool sound=PlayerPrefs.GetInt(Pref+"GateSound",0)==1;
            bool reduced=PlayerPrefs.GetInt(Pref+"GateMotion",0)==1;
            Key(sheet,sound?"Gate sound on":"Gate sound off",34,593,540,58,()=>Set("GateSound",sound?0:1),sound);
            Key(sheet,reduced?"Gate motion reduced":"Gate motion standard",599,593,563,58,()=>Set("GateMotion",reduced?0:1),reduced);
        }
    }
}
