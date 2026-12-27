using UnityEngine;
using ProjectSpark.Gameplay;
namespace ProjectSpark.UI.VisualTeaching {
internal static class SparkNativeTeachingV5Adapters {
internal static bool Read(SparkLevelLayout layout, SparkNativeTeachingV5 map) {
switch(layout.LevelDefinition.LevelNumber) {
case 94: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel94Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts != null) foreach(var item in p.parts) if(item) map.Site(item.name,item.transform);
if(p.routes!=null) for(int i=0;i<p.routes.Length;i++){var r=p.routes[i];if(r==null)continue; map.Route("Route "+(i+1)+" "+r.net,r.from,r.to,r.copper,r.backCopper,r.viaTop,r.viaBottom); }
return true; }
case 95: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel95Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts != null) foreach(var item in p.parts) if(item) map.Site(item.name,item.transform);
if(p.routes!=null) for(int i=0;i<p.routes.Length;i++){var r=p.routes[i];if(r==null)continue; map.Route("Route "+(i+1)+" "+r.net,r.from,r.to,r.copper,r.backCopper,r.viaTop,r.viaBottom); }
return true; }
case 96: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel103Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null && item.target) map.Site(item.target.name,item.target.transform);
if(p.routes!=null) for(int i=0;i<p.routes.Length;i++){var r=p.routes[i];if(r==null)continue;map.Route("Route "+(i+1),r.from,r.to,r.top,r.bottom,r.viaTop,r.viaBottom);}
return true; }
case 97: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel104Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null && item.target) map.Site(item.target.name,item.target.transform);
if(p.routes!=null) for(int i=0;i<p.routes.Length;i++){var r=p.routes[i];if(r?.segments==null)continue;foreach(var seg in r.segments)if(seg!=null)map.Route("Route "+(i+1)+" · L"+seg.layer,seg.from,seg.to,seg.line);}
return true; }
case 98: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel98Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 99: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel99Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 100: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel100Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 101: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.HiddenLayers.SparkLevel101Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 102: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SignalPhantom.SparkLevel102Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 103: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.PowerCore.SparkLevel103Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 104: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.MemoryMatrix.SparkLevel104Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 105: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.ExpansionNexus.SparkLevel105Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 106: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel106Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 107: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel107Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 108: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel108Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 109: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.ThermalEndurance.SparkLevel109Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 110: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SparkLevel110Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null && item.visual)map.Site(item.label,item.visual.transform);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 111: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SignalCrucible.SparkLevel111Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 112: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.EmcGauntlet.SparkLevel112Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 113: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.RedundancyCitadel.SparkLevel113Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 114: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.ThermalDominion.SparkLevel114Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 115: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SecureEnclave.SparkLevel115Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 116: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.DataPhoenix.SparkLevel116Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 117: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.PacketCitadel.SparkLevel117Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 118: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.DeterministicGrid.SparkLevel118Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 119: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.MotionCitadel.SparkLevel119Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 120: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.AxisForge.SparkLevel120Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 121: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.PerceptionNexus.SparkLevel121Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 122: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.AutonomySentinel.SparkLevel122Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 123: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.FlightSovereign.SparkLevel123Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 124: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.OrbitalBastion.SparkLevel124Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 125: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SignalHorizon.SparkLevel125Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 126: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.EclipseCore.SparkLevel126Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 127: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.ThermalAegis.SparkLevel127Process>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
if(p.parts!=null) foreach(var item in p.parts) if(item!=null)map.Site(item.label,item.footprint);
if(p.routes!=null) foreach(var r in p.routes)if(r!=null)map.Route(r.id+" · L"+r.layer+"→"+r.exitLayer+" "+r.net+" "+r.viaId,r.from,r.to,r.copper);
if(p.jumper!=null)map.Route("Authored jumper",p.jumper.from,p.jumper.to,p.jumper.copper);
return true; }
case 128: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
map.BoardSurface(p.substrate);
if(p.service != null) foreach(var item in p.service) if(item != null) map.Site(item.name, item.anchor);
if(p.faultSites != null) foreach(var item in p.faultSites) if(item != null) map.Site(item.name, item.anchor);
if(p.interfaceSites != null) foreach(var item in p.interfaceSites) if(item != null) map.Site(item.name, item.anchor);
if(p.railSites != null) for(int i=0;i<p.railSites.Length;i++) map.Site(i < global::ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop.RailNames.Length ? global::ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop.RailNames[i] : "Rail "+(i+1), p.railSites[i]);
return true; }
case 129: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
map.BoardSurface(p.substrate);
if(p.service != null) foreach(var item in p.service) if(item != null) map.Site(item.name, item.anchor);
if(p.faultSites != null) foreach(var item in p.faultSites) if(item != null) map.Site(item.name, item.anchor);
if(p.interfaceSites != null) foreach(var item in p.interfaceSites) if(item != null) map.Site(item.name, item.anchor);
if(p.railSites != null) for(int i=0;i<p.railSites.Length;i++) map.Site(i < global::ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop.RailNames.Length ? global::ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop.RailNames[i] : "Rail "+(i+1), p.railSites[i]);
return true; }
case 130: {
var all = layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop>(true);
if (all.Length != 1 || all[0].layout != layout) return false;
var p = all[0];
map.BoardSurface(p.substrate);
if(p.service != null) foreach(var item in p.service) if(item != null) map.Site(item.name, item.anchor);
if(p.diagnostics != null) foreach(var item in p.diagnostics) if(item != null) map.Site(item.name, item.anchor);
if(p.railSites != null) for(int i=0;i<p.railSites.Length;i++) map.Site(i < global::ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop.RailNames.Length ? global::ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop.RailNames[i] : "Rail "+(i+1), p.railSites[i]);
return true; }
default: return false;
}
}
}
}
