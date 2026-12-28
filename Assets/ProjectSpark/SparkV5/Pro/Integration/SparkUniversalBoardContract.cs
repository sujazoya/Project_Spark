using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    // Strongly typed adapter over the original board's serialized data and public actions.
    // No reflection, guessed pads, private-state writes or per-level solution wires.
    internal sealed partial class SparkUniversalBoardContract
    {
        internal sealed class Part
        {
            internal string label;
            internal SparkSwitch contact;
        }
        internal sealed class Route
        {
            internal string id;
            internal SparkTerminal from,to;
            internal SparkSwitch via;
        }
        internal MonoBehaviour owner;
        internal SparkLevelLayout layout;
        internal Part[] parts;
        internal Route[] routes;
        internal Func<int> stage;
        internal Func<bool> powered;
        internal Action<int> selectPart,selectRoute;
        internal Func<bool> fit, solder, inspect, plate, mount, connect;
        internal Action flux, focus, home;
        internal Func<bool> coolingPresent;
        internal bool Valid
        {
            get
            {
                if(!owner||!owner.isActiveAndEnabled||!layout||parts==null||parts.Length==0||
                    routes==null||routes.Length==0||stage==null||powered==null||connect==null)return false;
                var contacts=new HashSet<SparkSwitch>();
                foreach(var p in parts)
                    if(p==null || !p.contact || !p.contact.transform.IsChildOf(layout.transform)||!contacts.Add(p.contact))return false;
                var pairs=new HashSet<(int,int)>();
                foreach(var r in routes)
                {
                    if(r==null||!r.from||!r.to||r.from==r.to||
                        !r.from.transform.IsChildOf(layout.transform)||!r.to.transform.IsChildOf(layout.transform)||
                        (r.via&&!r.via.transform.IsChildOf(layout.transform)))return false;
                    int a=r.from.GetInstanceID(),b=r.to.GetInstanceID();
                    if(!pairs.Add(a<b?(a,b):(b,a)))return false;
                }
                return true;
            }
        }
        internal bool Seat(int i)
        {
            if(stage()!=0||powered()||parts[i].contact.IsClosed)return false;
            selectPart(i);
            if(!fit())return false;
            flux?.Invoke();
            if(!solder())
            {
                // Precision inspection is decided by the native controller's own rejection.
                if(inspect==null||!inspect()||!solder())return false;
            }
            return parts[i].contact.IsClosed;
        }
        internal static SparkUniversalBoardContract Resolve(SparkLevelLayout layout)
        {
            if(!layout||!layout.LevelDefinition)return null;
            return Bind(layout,layout.LevelDefinition.LevelNumber);
        }
        static T Unique<T>(SparkLevelLayout layout) where T:MonoBehaviour
        {
            var found=layout.GetComponentsInChildren<T>(true);
            return found.Length==1?found[0]:null;
        }
    }
}
