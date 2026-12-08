using System;
namespace ProjectSpark.GlobalServices.Health
{
    public enum SparkHealthWork { Solver, AI, LevelLoad }
    [Serializable] public struct SparkHealthSample
    {
        public double elapsed, fps, meanMs, p95Ms, maxMs, solverMeanMs, aiMeanMs, loadMeanMs, battery, cpuFrameMs, gpuFrameMs;
        public int nativeSlot, frames, slowFrames, stalls, gcCollections, warnings, errors, exceptions, lowMemory, solverCount, aiCount, loadCount, thermal;
        public long unityAllocatedBytes, unityReservedBytes, managedBytes, gcFrameBytes;
    }
    public sealed class SparkHealthFrameWindow
    {
        readonly float[] values, scratch;
        int head, count; double total; int slow, stalls; float max;
        public int Count => count;
        public SparkHealthFrameWindow(int capacity=4096){capacity=Math.Max(16,Math.Min(8192,capacity));values=new float[capacity];scratch=new float[capacity];}
        public static bool ValidMs(double ms)=>!double.IsNaN(ms)&&!double.IsInfinity(ms)&&ms>0&&ms<=3600000;
        bool Add(float ms){if(!ValidMs(ms))return false;values[head]=ms;head=(head+1)%values.Length;if(count<values.Length)count++;total+=ms;if(ms>33.3334f)slow++;if(ms>=250)stalls++;if(ms>max)max=ms;return true;}
        public SparkHealthSample Summarize(){var s=new SparkHealthSample();if(count==0)return s;Array.Copy(values,scratch,count);Array.Sort(scratch,0,count);s.p95Ms=scratch[Math.Max(0,(int)Math.Ceiling(count*.95)-1)]; // percentile over bounded latest samples
            // all-window mean, counts and peak, even when frame buffer wraps
            s.meanMs=total/accepted;s.fps=1000/s.meanMs;s.frames=accepted;s.slowFrames=slow;s.stalls=stalls;s.maxMs=max;return s;}
        int accepted;
        public bool Record(float ms){if(accepted==int.MaxValue||!Add(ms))return false;accepted++;return true;}
        public void Clear(){head=count=accepted=slow=stalls=0;total=0;max=0;}
    }
    public sealed class SparkHealthArchive
    {
        readonly SparkHealthSample[] rows;int head,count;
        public SparkHealthArchive(int capacity=120){rows=new SparkHealthSample[Math.Max(1,Math.Min(600,capacity))];}
        public int Count=>count;public int Capacity=>rows.Length;
        public void Add(SparkHealthSample s){rows[head]=s;head=(head+1)%rows.Length;if(count<rows.Length)count++;}
        public SparkHealthSample At(int index){if(index<0||index>=count)throw new ArgumentOutOfRangeException(nameof(index));return rows[(head-count+rows.Length+index)%rows.Length];}
        public void Clear(){head=count=0;}
    }
    public sealed class SparkHealthWorkWindow
    {
        readonly double[] totals=new double[3];readonly int[] counts=new int[3];
        public bool Record(SparkHealthWork work,double ms){int i=(int)work;if(i<0||i>=3||!SparkHealthFrameWindow.ValidMs(ms)||counts[i]==int.MaxValue)return false;totals[i]+=ms;counts[i]++;return true;}
        public int Count(SparkHealthWork work)=>counts[(int)work];
        public double Mean(SparkHealthWork work)=>Count(work)==0?-1:totals[(int)work]/Count(work);
        public void Clear(){Array.Clear(totals,0,3);Array.Clear(counts,0,3);}
    }
    public static class SparkHealthPolicy
    {
        public const bool RemoteTelemetryAllowed=false, AutoQualityAllowed=false;
        public static string Advice(SparkHealthSample s,double target=60){if(s.lowMemory>0)return "LOW MEMORY / inspect allocations and asset residency";if(s.frames==0)return "WAITING FOR FRAME DATA";if(s.stalls>0)return "FRAME STALL / inspect main thread and loading";if(s.thermal>=3)return "THERMAL PRESSURE / inspect graphics load";if(s.fps<target*.8||s.p95Ms>1000/target*1.5)return "FRAME BUDGET / profile CPU and GPU separately";return "FRAME WINDOW WITHIN TARGET / continue profiling";}
    }
}
