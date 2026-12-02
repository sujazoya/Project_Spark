using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectSpark.UniversalVFX
{
    public readonly struct SparkVFXHandle
    {
        internal readonly int id;
        internal readonly SparkVFXService owner;
        internal SparkVFXHandle(SparkVFXService owner,int id){this.owner=owner;this.id=id;}
        public bool IsAlive => owner && owner.Contains(id);
        public void Stop(){if(owner) owner.Stop(id);}
        public void SetIntensity(float value){if(owner)owner.SetIntensity(id,value);}
    }
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class SparkVFXService : MonoBehaviour
    {
        public SparkVFXDatabase database;
        public SparkVFXQuality quality;
        public SparkVFXWorldProfile world;
        public Camera observer;
        public Material smokeFlipbook,fireFlipbook,sparkStreak;
        public bool automaticQuality=true;
        [Range(0,64)] public int prewarm=8;
        readonly Dictionary<int,Slot> active=new Dictionary<int,Slot>();
        readonly Dictionary<string,SparkVFXDefinition> registry=new Dictionary<string,SparkVFXDefinition>();
        readonly Stack<Slot> pool=new Stack<Slot>();
        readonly List<int> expired=new List<int>();
        Mesh quad; int serial, reserved; float sample, elapsed; int frames; float adaptive=1;
        public int ActiveCount=>active.Count;
        public int PooledCount=>pool.Count;
        public int ReservedParticles=>reserved;
        public int Dropped {get;private set;}
        public float AdaptiveScale=>adaptive;
        static readonly int Tint=Shader.PropertyToID("_Tint"), Shape=Shader.PropertyToID("_Shape"), Strength=Shader.PropertyToID("_Strength"), Phase=Shader.PropertyToID("_Phase"), Opacity=Shader.PropertyToID("_Opacity");
        sealed class Slot
        {
            public GameObject root; public MeshRenderer mesh; public ParticleSystem ps; public ParticleSystemRenderer pr; public MaterialPropertyBlock block;
            public SparkVFXDefinition def; public Transform target; public bool attached; public Vector3 offset;
            public float age, intensity; public int count;
        }
        void Awake()
        {
            quad=new Mesh{name="Spark VFX procedural quad"};
            quad.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
            quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one}; quad.triangles=new[]{0,2,1,2,3,1}; quad.RecalculateBounds();
            if(!database) database=Resources.Load<SparkVFXDatabase>("SparkVFXDatabase"); Reindex();
            if(!quality && world && world.quality) quality=world.quality;
            if(!quality && database && database.qualities!=null && database.qualities.Length>=6) quality=database.qualities[Application.isMobilePlatform?1:5];
            if(!observer) observer=Camera.main;
            for(int i=0;i<Mathf.Min(prewarm,Limit);i++) pool.Push(Create());
        }
        public void Reindex(){registry.Clear();if(database && database.effects!=null) foreach(var e in database.effects) if(e && !string.IsNullOrEmpty(e.id)) registry[e.id]=e;}
        int Limit=>quality?Mathf.Clamp(quality.maxEffects,4,256):32;
        int ParticleLimit=>quality?Mathf.Max(0,quality.maxParticles):256;
        public void SetQuality(SparkVFXQuality q){quality=q;adaptive=1;Trim();}
        public bool Contains(int id)=>active.ContainsKey(id);
        public void SetIntensity(int id,float value){if(Finite(value)&&active.TryGetValue(id,out var s)){s.intensity=Mathf.Clamp(value,0,4);Paint(s);}}
        Slot Create()
        {
            var s=new Slot{root=new GameObject("VFX pooled instance"),block=new MaterialPropertyBlock()};
            s.root.SetActive(false); s.root.transform.SetParent(transform,false);
            var visual=new GameObject("Procedural surface");visual.transform.SetParent(s.root.transform,false);
            visual.AddComponent<MeshFilter>().sharedMesh=quad; s.mesh=visual.AddComponent<MeshRenderer>();s.mesh.shadowCastingMode=ShadowCastingMode.Off;s.mesh.receiveShadows=false;
            var p=new GameObject("CPU particles");p.transform.SetParent(s.root.transform,false);s.ps=p.AddComponent<ParticleSystem>();
            var main=s.ps.main;main.playOnAwake=false; main.simulationSpace=ParticleSystemSimulationSpace.Local;main.loop=false; main.duration=1;
            var em=s.ps.emission;em.enabled=false;var sh=s.ps.shape;sh.enabled=false;
            var pr=s.pr=p.GetComponent<ParticleSystemRenderer>();pr.shadowCastingMode=ShadowCastingMode.Off;pr.receiveShadows=false;pr.renderMode=ParticleSystemRenderMode.Billboard;
            return s;
        }
        public SparkVFXHandle Play(string id,Vector3 position,Transform attach=null,float intensity=1f)
        {return registry.TryGetValue(id,out var def)?Play(def,position,attach,intensity):default;}
        public SparkVFXHandle Play(SparkVFXDefinition def,Vector3 position,Transform attach=null,float intensity=1f)
        {
            if(!isActiveAndEnabled || !def || !def.material || string.IsNullOrEmpty(def.id) || !Finite(def.duration) || def.duration<=0 || !Finite(def.radius) || def.radius<=0 || !Finite(intensity) || !Finite(position.x)||!Finite(position.y)||!Finite(position.z))return default;
            if(def.priority<80 && observer && (observer.transform.position-position).sqrMagnitude>Mathf.Pow(quality?quality.maxDistance:25,2)){Dropped++;return default;}
            if(active.Count>=Limit){int victim=Victim(def.priority);if(victim==0){Dropped++;return default;}Stop(victim);}
            var s=pool.Count>0?pool.Pop():Create();s.def=def;s.target=attach;s.attached=attach!=null;s.offset=attach?attach.InverseTransformPoint(position):Vector3.zero;s.age=0;s.intensity=Mathf.Clamp(intensity,0,4);
            s.root.transform.SetPositionAndRotation(position,Quaternion.identity);s.root.transform.localScale=Vector3.one;
            s.mesh.sharedMaterial=def.material;s.mesh.transform.localScale=Vector3.one*Mathf.Max(.02f,def.radius)*2;
            s.count=Mathf.Min(Mathf.Clamp(Mathf.RoundToInt(def.particles*(quality?quality.particleScale:.5f)*adaptive),0,128),Mathf.Max(0,ParticleLimit-reserved));
            if(!database || !database.particleMaterial || s.intensity<=0)s.count=0;
            reserved+=s.count;s.root.SetActive(true);s.pr.enabled=true;if(observer)s.mesh.transform.rotation=observer.transform.rotation;s.ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=s.ps.main;main.maxParticles=Mathf.Max(1,s.count);main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,Mathf.Clamp(def.duration,.3f,3f));main.startSize=new ParticleSystem.MinMaxCurve(def.radius*.025f,def.radius*(def.shape==SparkVFXShape.Smoke?.6f:.1f));main.startSpeed=0;main.startColor=def.tint;main.gravityModifier=0;
            if(database && database.particleMaterial) s.pr.sharedMaterial=database.particleMaterial;
            var atlas=s.ps.textureSheetAnimation;atlas.enabled=false;Material flip=null;if(def.shape==SparkVFXShape.Smoke)flip=smokeFlipbook;else if(def.id=="thermal.burning"||def.id=="electrical.burning")flip=fireFlipbook;
            // Reset every pooled particle module before configuring the next effect.
            var col=s.ps.colorOverLifetime;col.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.65f,.55f),new GradientAlphaKey(0,1)});col.color=gradient;
            var size=s.ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,def.shape==SparkVFXShape.Smoke?AnimationCurve.Linear(0,.45f,1,1.6f):AnimationCurve.Linear(0,1,1,.1f));
            var noise=s.ps.noise;noise.enabled=def.shape==SparkVFXShape.Smoke;noise.strength=.08f;noise.frequency=.7f;
            s.pr.renderMode=ParticleSystemRenderMode.Billboard;
            if(def.id=="natural.ember"&&sparkStreak){s.pr.sharedMaterial=sparkStreak;s.pr.renderMode=ParticleSystemRenderMode.Stretch;s.pr.lengthScale=2.2f;s.pr.velocityScale=.15f;main.gravityModifier=.25f;main.startLifetime=new ParticleSystem.MinMaxCurve(.18f,.5f);}
            if(def.shape==SparkVFXShape.Smoke){main.startRotation=new ParticleSystem.MinMaxCurve(-3.14f,3.14f);main.startLifetime=new ParticleSystem.MinMaxCurve(1.2f,Mathf.Max(1.3f,def.duration*.9f));}else main.startRotation=0;
            if(flip){s.pr.sharedMaterial=flip;atlas.enabled=true;atlas.mode=ParticleSystemAnimationMode.Grid;atlas.numTilesX=4;atlas.numTilesY=4;atlas.animation=ParticleSystemAnimationType.WholeSheet;atlas.frameOverTime=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,0,1,1));atlas.cycleCount=1;}
            Paint(s); Emit(s); do{serial=serial==int.MaxValue?1:serial+1;}while(active.ContainsKey(serial));active.Add(serial,s);return new SparkVFXHandle(this,serial);
        }
        static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        void Emit(Slot s)
        {
            if(s.count==0)return;s.ps.Play();
            for(int i=0;i<s.count;i++){
                var dir=Random.onUnitSphere;var ep=new ParticleSystem.EmitParams{position=dir*s.def.radius*.08f,velocity=s.def.shape==SparkVFXShape.Smoke?Vector3.up*s.def.radius*.45f+dir*s.def.radius*.2f:dir*s.def.radius*2f};s.ps.Emit(ep,1);
            }
        }
        void Paint(Slot s)
        {
            float life=Mathf.Max(.02f,s.def.duration), t=s.def.loop?Mathf.Repeat(s.age/life,1):Mathf.Clamp01(s.age/life);
            float fade=s.def.loop?Mathf.Lerp(.7f,1,Mathf.Sin(t*6.283f)*.5f+.5f):Mathf.Min(Mathf.Clamp01(t*12+.08f),Mathf.Clamp01((1-t)*5));
            Color c=s.def.tint*(world?world.tint:Color.white);s.block.SetColor(Tint,c);s.block.SetFloat(Shape,(int)s.def.shape);s.block.SetFloat(Strength,Mathf.Max(0,Mathf.Min(quality?quality.emissionCap:3,s.def.emission*s.intensity*(world?world.intensity:1))));s.block.SetFloat(Phase,t);s.block.SetFloat(Opacity,s.def.opacity*fade*Mathf.Clamp01(s.intensity));s.mesh.SetPropertyBlock(s.block);
        }
        int Victim(int priority){int key=0,best=priority;float oldest=-1;foreach(var p in active){int rank=p.Value.def.priority;if(rank<best || (key!=0 && rank==best && p.Value.age>oldest)){key=p.Key;best=rank;oldest=p.Value.age;}}return key;}
        void Trim(){while(active.Count>Limit || reserved>ParticleLimit){int v=Victim(101);if(v==0)break;Stop(v);}}
        void LateUpdate()
        {
            if(automaticQuality){elapsed+=Time.unscaledDeltaTime;frames++;if(elapsed>=2){sample=elapsed/Mathf.Max(1,frames);adaptive=Mathf.Clamp(adaptive+(sample>.027f?-.15f:sample<.018f?.08f:0),.25f,1);elapsed=0;frames=0;}}
            if(active.Count==0)return;expired.Clear();float dt=Time.deltaTime;
            foreach(var p in active){var s=p.Value; if(!s.def || (s.attached && (!s.target || !s.target.gameObject.activeInHierarchy))){expired.Add(p.Key);continue;}float previous=s.age;s.age+=dt;if(!s.def.loop && s.age>=s.def.duration){expired.Add(p.Key);continue;}
                if(s.attached)s.root.transform.position=s.target.TransformPoint(s.offset);if(observer)s.mesh.transform.rotation=observer.transform.rotation;
                bool visible=s.def.priority>=80 || !observer || (s.root.transform.position-observer.transform.position).sqrMagnitude<=Mathf.Pow(quality?quality.maxDistance:25,2);s.mesh.enabled=visible;
                s.pr.enabled=visible;
                if(visible){Paint(s);if(s.def.loop && Mathf.FloorToInt(previous/Mathf.Max(.02f,s.def.duration))!=Mathf.FloorToInt(s.age/Mathf.Max(.02f,s.def.duration))) {s.ps.Clear();Emit(s);}}
            }foreach(int id in expired)Stop(id);
        }
        public void Stop(int id){if(!active.TryGetValue(id,out var s))return;active.Remove(id);reserved-=s.count;s.ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);s.root.SetActive(false);s.mesh.enabled=true;s.target=null;s.def=null;s.count=0;pool.Push(s);}
        public void StopAll(){expired.Clear();foreach(var p in active)expired.Add(p.Key);foreach(int id in expired)Stop(id);expired.Clear();}
        void OnDisable()=>StopAll();
        void OnDestroy(){if(quad)Destroy(quad);}
    }
}
