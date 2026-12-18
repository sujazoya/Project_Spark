using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
using ProjectSpark.FinalCharacter;

namespace ProjectSpark.Victory
{
    // Verified result observer only. No reward, save, evaluator or circuit writes.
    [DisallowMultipleComponent]
    public sealed class SparkVictoryDirector : MonoBehaviour
    {
        public LevelGamePlayManager manager;
        public SparkFinalFaceSignals faceSignals;
        public RectTransform safeRoot, card;
        public GameObject visualRoot;
        public CanvasGroup cardGroup;
        public SparkVictoryGraphic burst, seal;
        public TMP_Text levelLabel, titleLabel, objectiveLabel, stateLabel, detailLabel, nextLabel;
        public Button closeButton, nextButton;
        // Optional V2 references; existing V1 scenes continue to run until explicitly rebaked.
        public TMP_Text headline, objectiveDetails, electricalDetails, campaignDetails, timeLabel;
        public Button skipButton, replayButton;
        public AudioSource audioSource;
        [Tooltip("Enable only after assigning the correct game audio mixer/volume policy.")]
        public bool playChime;
        [Range(0f,1f)] public float chimeVolume = .45f;
        [Range(1f,5f)] public float effectsDuration = 3.2f;
        [Range(.1f,1f)] public float openDuration = .42f;
        [Range(.1f,.7f)] public float closeDuration = .20f;
        [Range(0,79)] public int reactionPriority = 30;
        public bool reducedMotion;
        public bool lowEffects;
        Coroutine animation;
        LevelGamePlayManager subscribed;
        SparkLevelDefinition wonLevel, timedLevel;
        bool consumed, preview, navigating, visible, closing, opening, hasStart;
        float fitScale = 1f, motionScale = 1f;
        double startTime;
        Result result;
        sealed class Result
        {
            public string title, level, tier, headline, objectives, detail, electrical, campaign, elapsed;
            public bool special;
        }
        void OnEnable()
        {
            HideImmediate();
            if (!Valid()) { Debug.LogError("[SparkVictoryOmega] Missing baked references. Recheck the Editor baker.", this); return; }
            closeButton.onClick.AddListener(Close); nextButton.onClick.AddListener(Continue);
            if (skipButton) skipButton.onClick.AddListener(Skip);
            if (replayButton) replayButton.onClick.AddListener(Replay);
            subscribed = manager;
            consumed = manager.IsCompleted; hasStart = false;
            subscribed.SparkV103EvaluatorCompleted += Verified;
            subscribed.LevelStarted += ResetForLevel; subscribed.LevelReset += ResetForLevel; subscribed.LevelFailed += Failed;
        }
        void OnDisable()
        {
            if (closeButton) closeButton.onClick.RemoveListener(Close);
            if (nextButton) nextButton.onClick.RemoveListener(Continue);
            if (skipButton) skipButton.onClick.RemoveListener(Skip);
            if (replayButton) replayButton.onClick.RemoveListener(Replay);
            if (subscribed)
            {
                subscribed.SparkV103EvaluatorCompleted -= Verified;
                subscribed.LevelStarted -= ResetForLevel; subscribed.LevelReset -= ResetForLevel; subscribed.LevelFailed -= Failed;
            }
            subscribed = null; HideImmediate();
        }
        bool Valid() => manager && safeRoot && card && visualRoot && cardGroup && burst && seal && levelLabel && titleLabel && objectiveLabel && stateLabel && detailLabel && nextLabel && closeButton && nextButton;
        void ResetForLevel(SparkLevelDefinition level)
        {
            consumed = false; HideImmediate(); timedLevel = level; hasStart = level != null; startTime = Time.unscaledTimeAsDouble;
        }
        void Failed(SparkLevelDefinition level, string reason) { HideImmediate(); }
        static string Clean(string s, int max=90)
        {
            s = (s ?? string.Empty).Replace('\r',' ').Replace('\n',' ').Trim();
            return s.Length > max ? s.Substring(0,max-3)+"..." : s;
        }
        static string Reading(float f, string unit) => float.IsNaN(f) || float.IsInfinity(f) ? "N/A" : f.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" "+unit;
        Result Capture(SparkLevelDefinition level)
        {
            var r = new Result { title = Clean(string.IsNullOrWhiteSpace(level.DisplayName)?level.LevelId:level.DisplayName),
                level = level.LevelNumber>0 ? $"LEVEL {level.LevelNumber:000}" : Clean(level.LevelId), tier="EVALUATOR VERIFIED", headline="MISSION COMPLETE",
                objectives=$"{manager.SatisfiedTargetCount:00} / {manager.ActiveTargetCount:00}", detail=Clean(manager.LastEvaluationMessage,180),
                campaign="Progression status unavailable", elapsed="Run timer unavailable", electrical="No valid power-source reading" };
            if (string.IsNullOrEmpty(r.detail)) r.detail="Native evaluator accepted the circuit.";
            if (manager.HasValidPowerSource)
                r.electrical=$"{Reading(manager.TargetVoltage,"V")}   |   {Reading(manager.TargetCurrent,"A")}   |   {Reading(manager.TargetPower,"W")}";
            if(hasStart && timedLevel==level)
            {
                double seconds=Math.Max(0,Time.unscaledTimeAsDouble-startTime);
                r.elapsed="RUN ELAPSED  "+TimeSpan.FromSeconds(Math.Min(seconds,359999d)).ToString(@"hh\:mm\:ss");
            }
            var b=new StringBuilder(256); var targets=manager.TargetResults;
            if(targets!=null) for(int i=0;i<Math.Min(4,targets.Count);i++)
            {
                var t=targets[i]; if(i>0)b.Append('\n');
                b.Append(t.satisfied?"PASS  ":"OPEN  ").Append(Clean(string.IsNullOrWhiteSpace(t.displayName)?t.targetId:t.displayName,48));
            }
            if(targets!=null && targets.Count>4)b.Append("\n+").Append(targets.Count-4).Append(" more objectives");
            r.detail = Clean(r.detail,140); r.objectives += "\n" + (b.Length>0?b.ToString():"Objective detail unavailable");
            var progress=manager.LevelProgression; var campaign=manager.Campaign;
            if(!progress || !campaign) return r;
            int total=0, completed=0; var seen=new HashSet<int>();
            foreach(int index in manager.GetCampaignLevelIndices()) if(seen.Add(index) && manager.GetLevel(index)) {total++; if(progress.IsCompleted(index))completed++;}
            // Check authored chapter membership as well: missing manager slots cannot count as a completed campaign.
            int authored=0; var authoredLevels=new HashSet<SparkLevelDefinition>(); bool validCampaign=campaign.Chapters!=null;
            if(campaign.Chapters!=null) foreach(var chapter in campaign.Chapters)
            {
                if(!chapter || chapter.Levels==null || chapter.Levels.Length==0) {validCampaign=false; continue;}
                foreach(var item in chapter.Levels) {if(!item){validCampaign=false;continue;} if(authoredLevels.Add(item))authored++; if(manager.GetLevelIndex(item)<0)validCampaign=false;}
            }
            r.campaign=$"CAMPAIGN  {completed} / {total} mapped levels";
            var currentChapter=campaign.FindChapter(level); bool chapterCleared=false;
            if(currentChapter && currentChapter.Levels!=null && currentChapter.Levels.Length>0)
            {
                int count=0, done=0; var chapterSeen=new HashSet<SparkLevelDefinition>(); bool valid=true;
                foreach(var item in currentChapter.Levels) {if(!item){valid=false;continue;} if(!chapterSeen.Add(item))continue;count++;int index=manager.GetLevelIndex(item);if(index<0){valid=false;continue;}if(progress.IsCompleted(index))done++;}
                chapterCleared=valid&&count>0&&done==count;
                r.campaign=$"{Clean(currentChapter.DisplayName,35)}  {done}/{count}\n"+r.campaign;
            }
            // A status celebration, never an achievement or first-time reward receipt.
            int times=progress.GetCompletionCount(manager.ActiveLevelIndex);
            if(times>1){r.tier="REPEAT VERIFIED";return r;}
            if(validCampaign && authored>0 && authored==total && completed==total && authoredLevels.Contains(level)) {r.headline="CAMPAIGN CLEARED";r.special=true;}
            else if(chapterCleared) {r.headline="CHAPTER CLEARED";r.special=true;}
            else if(manager.ActiveTargetCount>0 && manager.SatisfiedTargetCount==manager.ActiveTargetCount) r.tier="ALL OBJECTIVES SATISFIED";
            return r;
        }
        void Verified(SparkLevelDefinition level)
        {
            if (consumed || !isActiveAndEnabled || !Valid() || !level || manager.ActiveLevel != level || !manager.IsCompleted) return;
            consumed = true; HideImmediate(); wonLevel = level;
            // Capture evaluator evidence synchronously, before any later scene or circuit change.
            result=Capture(level);
            animation = StartCoroutine(ShowAfterEvaluation(level));
        }
        IEnumerator ShowAfterEvaluation(SparkLevelDefinition level)
        {
            yield return null;
            if (!manager || manager.ActiveLevel != level || !manager.IsCompleted) { animation = null; HideImmediate(); yield break; }
            BeginVisual(false);
            if (faceSignals && faceSignals.isActiveAndEnabled) faceSignals.Publish(this,SparkFinalFaceSignals.Signal.VerifiedSuccess,reactionPriority,effectsDuration);
            if(playChime && audioSource && audioSource.clip){audioSource.volume=chimeVolume;audioSource.Play();}
            Debug.Log("[SparkVictoryOmega] VERIFIED CELEBRATION: "+level.LevelId+" | "+result.tier+" | "+result.headline,this);
            yield return AnimateOpen(); animation=null;
        }
        void BeginVisual(bool isPreview)
        {
            preview=isPreview;visible=true;navigating=false;closing=false;opening=true;
            levelLabel.text=isPreview?"PREVIEW / NO GAME STATE CHANGES":"ENGINEERING CAMPAIGN / "+result.level;
            titleLabel.text=result.title;stateLabel.text=result.tier;detailLabel.text=result.detail;
            int split=result.objectives.IndexOf('\n'); objectiveLabel.text=split<0?result.objectives:result.objectives.Substring(0,split);
            if(headline)headline.text=result.headline;
            if(objectiveDetails)objectiveDetails.text=split<0?"":result.objectives.Substring(split+1);
            if(electricalDetails)electricalDetails.text=result.electrical;
            if(campaignDetails)campaignDetails.text=result.campaign;
            if(timeLabel)timeLabel.text=result.elapsed;
            visualRoot.SetActive(true);cardGroup.alpha=reducedMotion?1f:0f;
            cardGroup.interactable=true;cardGroup.blocksRaycasts=true;
            burst.special=result.special;seal.special=result.special;burst.lowQuality=lowEffects;seal.lowQuality=lowEffects;
            burst.gameObject.SetActive(!reducedMotion);seal.SetPhase(0f,reducedMotion?1f:0f);
            motionScale=reducedMotion?1f:.86f;Fit();RefreshNext();
            if(skipButton)skipButton.interactable=!reducedMotion;
        }
        IEnumerator AnimateOpen()
        {
            if(reducedMotion){FinishOpen();yield break;}
            float time=0f,lastFx=-1f;float duration=Mathf.Max(openDuration,effectsDuration)*(result.special?1.25f:1f);
            while(time<duration)
            {
                time+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(time/Mathf.Max(.01f,openDuration));float ease=1f-Mathf.Pow(1f-t,3f);
                cardGroup.alpha=ease;motionScale=Mathf.Lerp(.86f,1f,ease);Fit();
                if(time-lastFx>=1f/(lowEffects?15f:30f)){lastFx=time;float p=Mathf.Clamp01(time/duration);burst.SetPhase(p,1f);seal.SetPhase(p,ease);}
                yield return null;
            }
            FinishOpen();
        }
        void FinishOpen(){opening=false;cardGroup.alpha=1;motionScale=1;Fit();burst.gameObject.SetActive(false);seal.SetPhase(1,1);if(skipButton)skipButton.interactable=false;RefreshNext();}
        public void Skip(){if(!visible||closing||!opening)return;StopAnimation();FinishOpen();if(audioSource)audioSource.Stop();}
        void Fit()
        {
            if(!safeRoot||!card||Screen.width<=0||Screen.height<=0)return;
            Rect r=Screen.safeArea;Vector2 lo=new Vector2(r.xMin/Screen.width,r.yMin/Screen.height),hi=new Vector2(r.xMax/Screen.width,r.yMax/Screen.height);
            if(safeRoot.anchorMin!=lo)safeRoot.anchorMin=lo;if(safeRoot.anchorMax!=hi)safeRoot.anchorMax=hi;if(safeRoot.offsetMin!=Vector2.zero)safeRoot.offsetMin=Vector2.zero;if(safeRoot.offsetMax!=Vector2.zero)safeRoot.offsetMax=Vector2.zero;
            Rect a=safeRoot.rect;Vector2 design=card.sizeDelta;
            if(a.width>0&&a.height>0&&design.x>0&&design.y>0)fitScale=Mathf.Max(.01f,Mathf.Min(1f,Mathf.Min(a.width*.94f/design.x,a.height*.9f/design.y)));
            Vector3 scale=Vector3.one*(fitScale*motionScale);if(card.localScale!=scale)card.localScale=scale;
        }
        void OnRectTransformDimensionsChange(){if(visible)Fit();}
        void RefreshNext()
        {
            bool valid=!preview&&manager&&wonLevel&&manager.ActiveLevel==wonLevel&&manager.IsCompleted;
            int index=valid?manager.GetAdjacentLevelIndex(manager.ActiveLevelIndex,1):-1;
            bool can=index>=0&&manager.CanStartLevel(index);
            nextButton.interactable=can&&!navigating&&!closing&&!opening;
            nextLabel.text=preview?"PREVIEW ONLY":index<0?"NO NEXT LEVEL":can?"NEXT LEVEL  >":"NEXT LOCKED";
            if(replayButton)replayButton.interactable=valid&&!navigating&&!closing&&!opening&&manager.CanStartLevel(manager.ActiveLevelIndex);
        }
        public void Continue(){Navigate(false);}
        public void Replay(){Navigate(true);}
        void Navigate(bool replay)
        {
            if(!visible||preview||navigating||opening||closing||!manager||manager.ActiveLevel!=wonLevel||!manager.IsCompleted)return;
            int index=replay?manager.ActiveLevelIndex:manager.GetAdjacentLevelIndex(manager.ActiveLevelIndex,1);
            if(index<0||!manager.CanStartLevel(index)){RefreshNext();return;}
            var won=wonLevel;
            ProjectSpark.CircuitGate.SparkGateRoute.Level(manager,index,replay?"Replaying level":"Opening next level",()=>{
                if(!this||!visible||preview||closing||manager.ActiveLevel!=won||!manager.IsCompleted)return false;
                navigating=true;RefreshNext();
                return manager.StartLevel(index);
            },ok=>{
                if(!this)return;
                navigating=false;
                if(!visible)return;
                if(!ok)detailLabel.text="Native transition blocked. Review circuit, clear connections or return stock; retry from campaign.";
                RefreshNext();
            });
        }
        public void Close()
        {
            if(!visible||closing)return;closing=true;opening=false;StopAnimation();
            cardGroup.interactable=false;cardGroup.blocksRaycasts=false;
            if(faceSignals)faceSignals.Clear(this);if(audioSource)audioSource.Stop();
            if(reducedMotion){HideImmediate();return;}animation=StartCoroutine(AnimateClose());
        }
        IEnumerator AnimateClose(){float start=cardGroup.alpha,t=0;burst.gameObject.SetActive(false);while(t<closeDuration){t+=Time.unscaledDeltaTime;cardGroup.alpha=start*(1-Mathf.Clamp01(t/Mathf.Max(.01f,closeDuration)));yield return null;}animation=null;HideImmediate();}
        void StopAnimation(){if(animation!=null){StopCoroutine(animation);animation=null;}}
        void HideImmediate()
        {
            StopAnimation();visible=false;preview=false;navigating=false;opening=false;closing=false;wonLevel=null;result=null;
            if(faceSignals)faceSignals.Clear(this);if(audioSource)audioSource.Stop();
            if(cardGroup){cardGroup.alpha=0;cardGroup.interactable=false;cardGroup.blocksRaycasts=false;}
            if(visualRoot)visualRoot.SetActive(false);
        }
#if UNITY_EDITOR
        public void PreviewVisuals(){PreviewTier(0);}
        public void PreviewTier(int tier)
        {
            if(!Application.isPlaying||!isActiveAndEnabled||!Valid()||(visible&&!preview))return;
            HideImmediate();result=new Result{title="Light the Bulb",level="LEVEL 004",tier="VISUAL PREVIEW",headline=tier==2?"CAMPAIGN CLEARED":tier==1?"CHAPTER CLEARED":"MISSION COMPLETE",objectives="03 / 03\nPASS  Example objective A\nPASS  Example objective B\nPASS  Example objective C",detail="Illustrative only. No progression, audio, face reaction or navigation.",electrical="5 V   |   0.033 A   |   0.165 W (sample)",campaign="EXAMPLE CHAPTER  10/10\nCAMPAIGN  42/130 (sample)",elapsed="RUN ELAPSED  00:01:24 (sample)",special=tier>0};
            BeginVisual(true);animation=StartCoroutine(PreviewAnimation());
        }
        IEnumerator PreviewAnimation(){yield return AnimateOpen();animation=null;}
#endif
    }
}
