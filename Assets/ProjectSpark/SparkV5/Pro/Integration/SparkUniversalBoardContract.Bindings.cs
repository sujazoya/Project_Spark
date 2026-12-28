using System;
using System.Linq;
using ProjectSpark.Gameplay;
namespace ProjectSpark.SparkV5.Pro
{
    internal sealed partial class SparkUniversalBoardContract
    {
        private static SparkUniversalBoardContract Bind(SparkLevelLayout layout,int number)
        {
            switch(number)
            {
                case 101:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.HiddenLayers.SparkLevel101Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 102:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SignalPhantom.SparkLevel102Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 103:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.PowerCore.SparkLevel103Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 104:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.MemoryMatrix.SparkLevel104Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectBga
                    };
                }
                case 105:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.ExpansionNexus.SparkLevel105Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectBga
                    };
                }
                case 106:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SparkLevel106Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 107:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SparkLevel107Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.solder}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.via}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 108:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SparkLevel108Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.solder}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.via}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView
                    };
                }
                case 109:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.ThermalEndurance.SparkLevel109Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null||!b.heatsink||!b.spreader)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts,
                        mount=()=> (b.heatsink.activeSelf||b.ToggleCooling(true))&&
                            (b.spreader.activeSelf||b.ToggleCooling(false))&&b.CoolingMounted,
                        coolingPresent=()=>b.CoolingMounted
                    };
                }
                case 110:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SparkLevel110Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.via}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectInventory(i);},selectRoute=b.SelectRoute,connect=b.ConnectRoute,
                        fit=b.Fit,solder=b.Solder,plate=b.PlateVia,focus=b.FocusRoute,home=b.Home,
                        flux=b.ApplyFlux,mount=b.MountCooling,coolingPresent=()=>b.cooling!=null&&b.cooling.All(p=>p&&p.activeSelf)
                    };
                }
                case 111:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SignalCrucible.SparkLevel111Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 112:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.EmcGauntlet.SparkLevel112Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null||b.shields==null||b.shields.Length!=3||b.shields.Any(x=>!x))return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts,
                        mount=()=>
                        {
                            for(int i=0;i<b.shields.Length;i++)
                                if(!b.shields[i].activeSelf&&!b.ToggleShield(i))return false;
                            return b.ShieldsMounted;
                        },
                        coolingPresent=()=>b.ShieldsMounted
                    };
                }
                case 113:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.RedundancyCitadel.SparkLevel113Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 114:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.ThermalDominion.SparkLevel114Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 115:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SecureEnclave.SparkLevel115Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 116:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.DataPhoenix.SparkLevel116Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 117:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.PacketCitadel.SparkLevel117Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 118:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.DeterministicGrid.SparkLevel118Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 119:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.MotionCitadel.SparkLevel119Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 120:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.AxisForge.SparkLevel120Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 121:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.PerceptionNexus.SparkLevel121Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 122:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.AutonomySentinel.SparkLevel122Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 123:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.FlightSovereign.SparkLevel123Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 124:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.OrbitalBastion.SparkLevel124Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 125:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.SignalHorizon.SparkLevel125Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 126:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.EclipseCore.SparkLevel126Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                case 127:
                {
                    var b=Unique<global::ProjectSpark.Gameplay.ThermalAegis.SparkLevel127Process>(layout);
                    if(!b||b.layout!=layout||b.parts==null||b.routes==null||b.jumper==null)return null;
                    return new SparkUniversalBoardContract{owner=b,layout=layout,stage=()=>b.Stage,powered=()=>b.Powered,
                        parts=b.parts.Select(p=>p==null?null:new Part{label=p.label,contact=p.contact}).ToArray(),
                        routes=b.routes.Concat(new[]{b.jumper}).Select(r=>r==null?null:new Route{id=r.id,from=r.from,to=r.to,via=r.barrel}).ToArray(),
                        selectPart=i=>{b.SelectFootprint(i);b.SelectPart(i);},selectRoute=b.SelectRoute,connect=b.ConnectPads,
                        fit=b.FitPart,solder=b.Solder,plate=b.PlateVia,focus=b.PadView,home=b.BoardView,
                        inspect=b.InspectContacts
                    };
                }
                default:return null;
            }
        }
    }
}
