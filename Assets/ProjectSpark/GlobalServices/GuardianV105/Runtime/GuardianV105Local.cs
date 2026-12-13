using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.PlayerUniverse;
using ProjectSpark.GlobalServices.NativeProgressionV103;
using ProjectSpark.GlobalServices.CloudVaultV104;
namespace ProjectSpark.GlobalServices.GuardianV105 {
    [Serializable] public sealed class GuardianLocalResult105 {
        public string schema="spark.guardian.local.v105", authority="LOCAL_CORRELATION_ONLY", status="NOT_RUN", production="BLOCKED", competitive="BLOCKED", commerce="BLOCKED", nativeUpload="BLOCKED", liveAttestation="NOT_VERIFIED";
        public bool identityPresent, ledgerValid, archivePresent, archiveValid, archiveMatches, sessionStable, buildPerformed, sdkInitialized, nativeSaveChanged;
        public int records, localAchievementCandidates;
    }
    public static class GuardianV105Local {
        public static bool ArchiveMatches(GuestDraft104 draft,LedgerV103 ledger,string owner) {
            if(!ProgressionV103Rules.Valid(ledger,owner,ProgressionV103Rules.MapHash)||!GuestArchive104.Valid(draft)||draft.ownerHash!=owner) return false;
            return draft.ledgerPayload==JsonUtility.ToJson(ledger)&&draft.ledgerHash==UniverseRules.Hash(draft.ledgerPayload);
        }
        public static GuardianLocalResult105 Inspect() {
            var result=new GuardianLocalResult105();
            if(!Application.isPlaying){result.status="PLAY_MODE_REQUIRED";return result;}
            var identity=SparkIdentityManager.Instance;result.identityPresent=identity!=null;
            if(!identity){result.status="OFFLINE_IDENTITY_REQUIRED";return result;}
            string owner=ProgressionV103Rules.GuestOwner(identity.LocalGuestId,identity.CloudReady,identity.Busy,identity.CloudUid);
            if(string.IsNullOrEmpty(owner)){result.status="OFFLINE_GUEST_REQUIRED";return result;}
            try {
                var store=new ProgressionV103Store(Path.Combine(Application.persistentDataPath,"SparkNativeProgressionV103",Application.isEditor?"Editor":"Player"),owner,ProgressionV103Rules.MapHash);
                var ledger=store.Load();result.ledgerValid=ProgressionV103Rules.Valid(ledger,owner,ProgressionV103Rules.MapHash);if(!result.ledgerValid){result.status="LEDGER_INVALID";return result;}
                result.records=ledger.records.Count;result.localAchievementCandidates=ProgressionV103Rules.Achievements(ledger).Length;
                if(result.records==0){result.status="NO_LOCAL_COMPLETION";return result;}
                var draft=GuestArchive104.FromLedger(ledger,owner);string payload=JsonUtility.ToJson(draft);
                string path=Path.Combine(SparkCloudVaultV104.GuestRoot,UniverseRules.Hash(payload)+".json");
                result.archivePresent=File.Exists(path);if(!result.archivePresent){result.status="CURRENT_ARCHIVE_MISSING";return result;}
                var archived=JsonUtility.FromJson<GuestDraft104>(VaultPolicy104.Unpack(VaultPolicy104.Read(path)));
                result.archiveValid=GuestArchive104.Valid(archived);result.archiveMatches=ArchiveMatches(archived,ledger,owner);
                var again=store.Load();result.sessionStable=SparkIdentityManager.Instance==identity && owner==ProgressionV103Rules.GuestOwner(identity.LocalGuestId,identity.CloudReady,identity.Busy,identity.CloudUid)&&JsonUtility.ToJson(again)==JsonUtility.ToJson(ledger);
                result.status=result.archiveValid&&result.archiveMatches&&result.sessionStable?"LOCAL_LEDGER_ARCHIVE_MATCH":"LOCAL_REVIEW_REQUIRED";
            }catch(Exception ex){result.status="LOCAL_READ_BLOCKED_"+ex.GetType().Name;}
            return result;
        }
    }
}