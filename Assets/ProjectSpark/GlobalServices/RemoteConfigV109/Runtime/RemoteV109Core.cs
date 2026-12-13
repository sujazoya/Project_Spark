using System;
using System.Globalization;
using System.Collections.Generic;
namespace ProjectSpark.GlobalServices.RemoteConfigV109
{
    // Closed, read-only configuration contract. No native game or provider authority.
    public sealed class RemoteV109Config
    {
        public readonly int Revision, RefreshSeconds, FrameTarget, Notice;
        public readonly bool ShowDiagnostics;
        internal RemoteV109Config(int revision, int refreshSeconds, int frameTarget, int notice, bool showDiagnostics)
        { Revision=revision; RefreshSeconds=refreshSeconds; FrameTarget=frameTarget; Notice=notice; ShowDiagnostics=showDiagnostics; }
        public static RemoteV109Config Defaults => new RemoteV109Config(0, 60, 60, 0, false);
        public string Encode() => string.Format(CultureInfo.InvariantCulture,"schema=1\nrevision={0}\nrefresh_seconds={1}\nframe_target={2}\nnotice={3}\nshow_diagnostics={4}\n",Revision,RefreshSeconds,FrameTarget,Notice,ShowDiagnostics?"true":"false");
        public string NoticeLabel => Notice==1?"Maintenance notice (preview only)":Notice==2?"Update notice (preview only)":"None";
        public static bool TryParse(string text, out RemoteV109Config config, out string reason)
        {
            config=null; reason="Invalid closed schema";
            if(string.IsNullOrEmpty(text)||text.Length>2048) return false;
            foreach(char c in text) if(c!='\n'&&c!='\r'&&(c<32||c>126)) return false;
            var fields=new Dictionary<string,string>(StringComparer.Ordinal);
            string[] lines=text.Replace("\r\n","\n").Split('\n');
            for(int i=0;i<lines.Length;i++) {
                string line=lines[i]; if(i==lines.Length-1&&line.Length==0) continue;
                int eq=line.IndexOf('='); if(eq<=0||eq!=line.LastIndexOf('=')) return false;
                string key=line.Substring(0,eq), value=line.Substring(eq+1);
                switch(key) { case "schema":case "revision":case "refresh_seconds":case "frame_target":case "notice":case "show_diagnostics":break; default:reason="Unknown key";return false; }
                if(fields.ContainsKey(key)){reason="Duplicate key";return false;} fields.Add(key,value);
            }
            if(fields.Count!=6||fields["schema"]!="1") return false;
            if(!Number(fields["revision"],1,1000000000,out int rev)||!Number(fields["refresh_seconds"],15,3600,out int sec)||!Number(fields["frame_target"],30,120,out int fps)||!Number(fields["notice"],0,2,out int notice)) {reason="Value out of range";return false;}
            string flag=fields["show_diagnostics"]; if(flag!="true"&&flag!="false") return false;
            config=new RemoteV109Config(rev,sec,fps,notice,flag=="true"); reason="Valid local candidate"; return true;
        }
        static bool Number(string s,int low,int high,out int n) => int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=low&&n<=high&&s==n.ToString(CultureInfo.InvariantCulture);
    }
    public sealed class RemoteV109State
    {
        public readonly RemoteV109Config Active, Previous;
        public readonly int HighWater;
        public RemoteV109State():this(RemoteV109Config.Defaults,RemoteV109Config.Defaults,0){}
        internal RemoteV109State(RemoteV109Config active,RemoteV109Config previous,int high){Active=active;Previous=previous;HighWater=high;}
        public bool TryActivate(RemoteV109Config candidate,out RemoteV109State next)
        {
            next=this; if(candidate==null||candidate.Revision<=HighWater) return false;
            next=new RemoteV109State(candidate,Active,candidate.Revision);return true;
        }
        public bool TryRollback(out RemoteV109State next)
        {
            next=this; if(Previous.Revision==Active.Revision||Active.Revision==0) return false;
            // Consume the rollback slot; never lower the high-water revision or toggle between snapshots.
            next=new RemoteV109State(Previous,Previous,HighWater);return true;
        }
        public static bool LiveDeliveryAllowed => false;
    }
}
