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

        void Campaign()
        {
            Begin(Page.Campaign);
            var section=chapters[chapter];
            int count=0;
            foreach (int i in campaign) if(levels.Campaign.FindChapter(levels.GetLevel(i))==section) count++;
            Title("CHAPTER "+section.ChapterNumber.ToString("D2")+"    /    "+count+" LEVELS",section.DisplayName);
            Key(sheet,"Previous chapter",767,127,190,60,chapter>0?()=>{chapter--;offset=0;Campaign();}:null);
            Key(sheet,"Next chapter",972,127,190,60,chapter+1<chapters.Count?()=>{chapter++;offset=0;Campaign();}:null);
            int position=0,shown=0;
            foreach(int index in campaign)
            {
                var level=levels.GetLevel(index);
                if(levels.Campaign.FindChapter(level)!=section || position++<offset) continue;
                if(shown>=4) break;
                int x=34+shown++*286;
                var card=Plate(sheet,level.name,x,219,272,342,Tile);
                Art(card,Banner(level.LevelNumber),0,0,272,143);
                bool done=progress.IsCompleted(index), allowed=CanPlay(index);
                TextAt(card,"LEVEL "+level.LevelNumber.ToString("D3")+(done?"    /    COMPLETE":""),14,150,244,31,16,Aqua,true);
                TextAt(card,level.DisplayName,14,183,244,52,21,Snow,true);
                string state=(Loaded(index)?levels.SatisfiedTargetCount+" / ":"")+level.TargetCount+(level.TargetCount==1?" target":" targets");
                TextAt(card,state+(levels.ChapterAccess?"   /   "+levels.ChapterAccess.ActiveMode:""),14,237,244,37,16,Soft);
                Key(card,allowed?(Loaded(index)?"Continue":"Play level "+level.LevelNumber):"Locked",11,278,250,54,allowed?()=>Pick(index):null,allowed);
            }
            TextAt(sheet,"Levels "+(offset+1)+" - "+(offset+shown)+"  /  "+count+"     Complete previous lessons to progress.",34,591,700,50,18,Soft);
            Key(sheet,"Previous",767,587,190,58,offset>0?()=>{offset-=4;Campaign();}:null);
            Key(sheet,"Next",972,587,190,58,offset+4<count?()=>{offset+=4;Campaign();}:null);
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
