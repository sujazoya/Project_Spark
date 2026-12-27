using System;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.CircuitGate
{
    // Per-request adapter only. The caller owns loading and verifies its destination.
    internal sealed class SparkGateRoute : ISparkGateOperation
    {
        readonly Action<SparkGateCoordinator,int> begin;
        readonly Func<bool> source;
        SparkGateRoute(Action<SparkGateCoordinator,int> begin, Func<bool> source)
        {
            this.begin=begin;
            this.source=source;
        }

        internal static void Run(string label, Action<SparkGateCoordinator,int> start, Func<bool> source)
        {
            var gate=SparkCircuitGate.Instance;
            if(gate && gate.TryGetComponent<SparkGateCoordinator>(out var coordinator))
            {
                var result=coordinator.TryNavigate(label,label,new SparkGateRoute(start,source),out _);
                if(result!=SparkGateCoordinator.StartResult.Unavailable)return;
            }
            if(!SparkCircuitGate.IsBlockingGameplayInput)start(null,0);
        }

        public bool CanRequestCancel => false;
        public void RequestCancel(int ticket) { /* Only pre-commit cancellation is safe. */ }
        public void Begin(SparkGateCoordinator coordinator,int ticket)
        {
            try { begin(coordinator,ticket); }
            catch(Exception ex)
            {
                Debug.LogException(ex);
                Failed(coordinator,ticket,ex.GetType().Name,source);
            }
        }

        internal static void Failed(SparkGateCoordinator gate,int ticket,string reason,Func<bool> usable)
        {
            if(!gate)return;
            if(usable()!=true && !ProjectSpark.Bootstrap.Bootstrap.RestoreGateError())
            {
                gate.RequireRecovery(ticket,reason);
                return;
            }
            if(!gate.ResolveFailure(ticket,reason,true))gate.RequireRecovery(ticket,reason);
        }

        internal static bool Loaded(LevelGamePlayManager m,int index)
        {
            if(!m||!m.isActiveAndEnabled||index<0||m.ActiveLevelIndex!=index||!m.LayoutLoader||
                !m.CircuitSystem||!m.ElectricalSolver||!m.SceneBindings)return false;
            var layout=m.LayoutLoader.ActiveLayout;
            return layout && layout.gameObject.activeInHierarchy &&
                layout.LevelDefinition==m.GetLevel(index) && m.ActiveLevel==layout.LevelDefinition &&
                m.SceneBindings==m.LayoutLoader.ActiveBindings &&
                (m.IsPlaying||m.IsCompleted||m.RuntimeState==LevelGamePlayManager.LevelRuntimeState.Failed);
        }

        internal static void Level(LevelGamePlayManager manager,int index,string label,
            Func<bool> commit, Action<bool> completed=null)
        {
            if(!manager)return;
            int old=manager.ActiveLevelIndex;
            var expected=index>=0&&index<manager.LevelCount?manager.GetLevel(index):null;
            var previous=manager.LayoutLoader?manager.LayoutLoader.ActiveLayout:null;
            bool Source()=>Loaded(manager,old)&&manager.LayoutLoader.ActiveLayout==previous;
            Run(label,(gate,id)=>{
                bool ok=false;
                try
                {
                    ok=manager&&manager.isActiveAndEnabled&&expected&&manager.GetLevel(index)==expected&&
                        manager.CanStartLevel(index)&&commit()&&Loaded(manager,index);
                }
                finally {completed?.Invoke(ok);}
                if(!gate)return;
                if(ok && Loaded(manager,index))
                    gate.ReadyAfterLayoutCleanup(id, () => Loaded(manager,index), Source,
                        () => Loaded(manager,index) && manager.LayoutLoader.CanReclaimUnusedAssets &&
                            ProjectSpark.Bootstrap.Bootstrap.CanMaintainLevelMemory());
                else Failed(gate,id,"Level change blocked",Source);
            },Source);
        }
    }
}
