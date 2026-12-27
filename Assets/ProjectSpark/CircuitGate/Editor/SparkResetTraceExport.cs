using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

internal static class SparkResetTraceExport
{
    const string Root = "Reports/SparkAdaptiveRuntimeV3V5Validation/ChapterAndReset/";
    public static void Run()
    {
        var loader = typeof(ProfilerDriver).GetMethod("LoadProfile",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            null, new[] {typeof(string), typeof(bool)}, null);
        if (loader == null) throw new MissingMethodException("ProfilerDriver.LoadProfile(string,bool)");
        loader.Invoke(null, new object[] {Path.GetFullPath(Root+"scene-reset.raw"), false});
        using var output = new StreamWriter(Root+"Reset_Profiler_Hierarchy.csv");
        output.WriteLine("Frame,Thread,Path,TotalMs,SelfMs,GCBytes");
        int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
        if (first < 0 || last < first) throw new InvalidOperationException("No frames loaded");
        for (int frame = first; frame <= last; frame++)
        for (int thread = 0; thread < 64; thread++)
        {
            using var raw = ProfilerDriver.GetRawFrameDataView(frame, thread);
            if (!raw.valid) break;
            using var hierarchy = ProfilerDriver.GetHierarchyFrameDataView(frame, thread,
                HierarchyFrameDataView.ViewModes.Default, HierarchyFrameDataView.columnDontSort, false);
            if (!hierarchy.valid) continue;
            Walk(hierarchy, hierarchy.GetRootItemID(), "", frame, raw.threadName, output, 0);
        }
        Debug.Log($"Reset trace exported frames {first}–{last}");
    }

    static void Walk(HierarchyFrameDataView data, int id, string parent, int frame, string thread, StreamWriter output, int depth)
    {
        if (depth > 96) return;
        string name = data.GetItemName(id);
        string path = parent.Length == 0 ? name : parent + " / " + name;
        double total = data.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnTotalTime);
        double self = data.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnSelfTime);
        double gc = data.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnGcMemory);
        if (total >= 0.03 || gc > 0 || depth < 2)
            output.WriteLine(FormattableString.Invariant($"{frame},{Quote(thread)},{Quote(path)},{total:F4},{self:F4},{gc:F0}"));
        var children = new List<int>();
        data.GetItemChildren(id, children);
        foreach (int child in children) Walk(data, child, path, frame, thread, output, depth+1);
    }

    static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
}
