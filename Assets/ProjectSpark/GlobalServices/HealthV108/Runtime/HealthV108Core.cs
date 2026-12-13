using System;
using System.Threading;

namespace ProjectSpark.GlobalServices.HealthV108
{
    // Closed schema: no names, account identifiers, strings, paths, voice, or raw exceptions.
    public enum Signal { Sample, LowMemory, Warning, Error, Exception, Assert, Pause, Resume, FocusLost, FocusGained, ReachabilityChanged, LevelStarted, LevelEnded, ObjectiveVerified, AbilitySucceeded, AbilityFailed, ServiceReady, ServiceUnavailable }
    public enum Source { Health, NativeProgression, NativeObjectiveEvaluator, NativeAI, NativeService }
    [Serializable] public struct Entry { public long sequence; public int seconds; public Signal signal; public Source source; public int value; public int detail; }
    [Serializable] public sealed class Snapshot
    {
        public string schema = "spark.health.local.v108";
        public string authority = "LOCAL_DIAGNOSTIC_ONLY";
        public string production = "BLOCKED";
        public string remoteDelivery = "NOT_IMPLEMENTED";
        public string nativeBindings = "NOT_CERTIFIED";
        public string generatedUtc;
        public long accepted, overwritten, rejected, rateLimited;
        public Entry[] entries;
    }
    public sealed class LocalBuffer
    {
        public const int MaxCapacity = 512;
        readonly Entry[] ring;
        readonly object gate = new object();
        readonly long[] lastNative = new long[5];
        int head, count, lastSecond, budget;
        long sequence, overwritten, rejected, rateLimited;
        public LocalBuffer(int capacity = MaxCapacity)
        {
            if (capacity < 1 || capacity > MaxCapacity) throw new ArgumentOutOfRangeException(nameof(capacity));
            ring = new Entry[capacity];
        }
        public static bool Allowed(Source source, Signal signal, int value, int detail)
        {
            if (detail < 0 || value < 0) return false;
            switch (source)
            {
                case Source.Health:
                    switch (signal)
                    {
                        case Signal.Sample: return value <= 1000 && detail <= 1048576; // FPS x10 capped at 100 FPS; allocated MiB
                        case Signal.ReachabilityChanged: return value <= 2 && detail == 0;
                        case Signal.LowMemory: case Signal.Warning: case Signal.Error: case Signal.Exception: case Signal.Assert:
                        case Signal.Pause: case Signal.Resume: case Signal.FocusLost: case Signal.FocusGained: return value == 0 && detail == 0;
                        default: return false;
                    }
                case Source.NativeProgression: return (signal == Signal.LevelStarted || signal == Signal.LevelEnded) && value >= 1 && value <= 130 && detail == 0;
                case Source.NativeObjectiveEvaluator: return signal == Signal.ObjectiveVerified && value >= 1 && value <= 130 && detail == 0;
                case Source.NativeAI: return (signal == Signal.AbilitySucceeded || signal == Signal.AbilityFailed) && value == 0 && detail <= 600000;
                case Source.NativeService: return (signal == Signal.ServiceReady || signal == Signal.ServiceUnavailable) && value >= 1 && value <= 12 && detail == 0;
                default: return false;
            }
        }
        // sourceRevision is a strictly increasing session-local sequence provided by the trusted adapter; not a player ID.
        public bool TryRecord(Source source, Signal signal, int second, int value = 0, int detail = 0, long sourceRevision = 0)
        {
            lock (gate)
            {
                if (second < 0 || !Allowed(source, signal, value, detail) || (source == Source.Health && sourceRevision != 0)) { rejected++; return false; }
                if (source != Source.Health && (sourceRevision <= 0 || sourceRevision <= lastNative[(int)source])) { rejected++; return false; }
                if (second < lastSecond) { rejected++; return false; }
                if (second != lastSecond) { lastSecond = second; budget = 0; }
                if (budget >= 24) { rateLimited++; return false; }
                budget++;
                if (source != Source.Health) lastNative[(int)source] = sourceRevision;
                ring[head] = new Entry { sequence = ++sequence, seconds = second, signal = signal, source = source, value = value, detail = detail };
                head = (head + 1) % ring.Length;
                if (count == ring.Length) overwritten++; else count++;
                return true;
            }
        }
        public Snapshot Capture()
        {
            lock (gate)
            {
                var data = new Entry[count];
                int start = (head - count + ring.Length) % ring.Length;
                for (int i = 0; i < count; i++) data[i] = ring[(start + i) % ring.Length];
                return new Snapshot { generatedUtc = DateTime.UtcNow.ToString("o"), accepted = sequence, overwritten = overwritten, rejected = rejected, rateLimited = rateLimited, entries = data };
            }
        }
    }
    // Background log callbacks can increment only category counters; never store the raw log or stack.
    public sealed class LogCounters
    {
        readonly int[] pending = new int[4];
        public void Add(int category)
        {
            if ((uint)category >= 4) return;
            int old;
            do { old = Volatile.Read(ref pending[category]); if (old >= 1000000) return; }
            while (Interlocked.CompareExchange(ref pending[category], old + 1, old) != old);
        }
        public int Drain(int category) { return (uint)category < 4 ? Interlocked.Exchange(ref pending[category], 0) : 0; }
    }
}
