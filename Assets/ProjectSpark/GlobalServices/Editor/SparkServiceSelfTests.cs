using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.GlobalServices.EditorTools
{
    public static class SparkServiceSelfTests
    {
        [MenuItem("Project Spark/Global Services/Run Foundation Tests")]
        public static void Run()
        {
            var results=new List<string>();int failures=0;
            void Check(string name,Action test){try{test();results.Add("PASS "+name);}catch(Exception ex){failures++;results.Add("FAIL "+name+": "+ex.GetType().Name+" "+ex.Message);}}
            void Require(bool b){if(!b)throw new InvalidOperationException("Assertion failed");}
            Check("24 unique definitions and topological order",()=>{var seen=new HashSet<ServiceId>();foreach(var def in SparkServiceCatalog.All){foreach(var dep in def.Dependencies)Require(seen.Contains(dep));Require(seen.Add(def.Id));}Require(seen.Count==24);});
            Check("Every enum registered",()=>Require(SparkServiceCatalog.All.Count==Enum.GetValues(typeof(ServiceId)).Length));
            Check("Live never accepts mocked dependency",()=>{var def=new ServiceDefinition(ServiceId.CloudSave,"test",true,ServiceId.Identity);Require(!SparkServiceCatalog.DependenciesReady(def,ServiceMode.Live,_=>ServiceState.MockReady));});
            Check("Mock can accept mocked dependency",()=>{var def=new ServiceDefinition(ServiceId.CloudSave,"test",true,ServiceId.Identity);Require(SparkServiceCatalog.DependenciesReady(def,ServiceMode.Mock,_=>ServiceState.MockReady));});
            Check("Failed dependency blocks",()=>{var def=new ServiceDefinition(ServiceId.CloudSave,"test",true,ServiceId.Identity);Require(!SparkServiceCatalog.DependenciesReady(def,ServiceMode.Mock,_=>ServiceState.Failed));});
            Check("Unconfigured mode disabled",()=>{var s=ScriptableObject.CreateInstance<SparkGlobalServicesSettings>();try{Require(s.ModeFor(ServiceId.Identity)==ServiceMode.Disabled);}finally{UnityEngine.Object.DestroyImmediate(s);}});
            Check("Duplicate entries fail closed",()=>{var s=ScriptableObject.CreateInstance<SparkGlobalServicesSettings>();try{s.services=new[]{new SparkGlobalServicesSettings.Entry{id=ServiceId.Identity,mode=ServiceMode.Live},new SparkGlobalServicesSettings.Entry{id=ServiceId.Identity,mode=ServiceMode.Mock}};Require(s.ModeFor(ServiceId.Identity)==ServiceMode.Disabled);}finally{UnityEngine.Object.DestroyImmediate(s);}});
            Check("No security, billing or ads mock",()=>{foreach(var d in SparkServiceCatalog.All)if(d.Id==ServiceId.Integrity||d.Id==ServiceId.Billing||d.Id==ServiceId.Entitlements||d.Id==ServiceId.Advertising||d.Id==ServiceId.Leaderboards)Require(!d.MockAllowed);});
            string temp=Path.Combine(Path.GetTempPath(),"SparkGsTest-"+Guid.NewGuid().ToString("N"));
            try{
                Check("Local sandbox persists isolated profile and level",()=>{var s=new SparkLocalSandbox(temp);var id=s.PlayerId;s.SetLevel(4);var t=new SparkLocalSandbox(temp);Require(t.Level==4&&t.PlayerId==id&&id.StartsWith("mock-"));});
                Check("Mock achievement is idempotent",()=>{var s=new SparkLocalSandbox(temp);Require(s.Unlock("test"));Require(!new SparkLocalSandbox(temp).Unlock("test"));});
                Check("Invalid level rejected",()=>{var s=new SparkLocalSandbox(temp);bool rejected=false;try{s.SetLevel(0);}catch(ArgumentOutOfRangeException){rejected=true;}Require(rejected&&s.Level==4);});
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
            Directory.CreateDirectory(SparkServiceAudit.ReportRoot);File.WriteAllLines(Path.Combine(SparkServiceAudit.ReportRoot,"FoundationTests.txt"),results);if(failures>0)Debug.LogError("Spark foundation failures: "+failures);else Debug.Log("Spark foundation checks passed: "+results.Count);
        }
    }
}
