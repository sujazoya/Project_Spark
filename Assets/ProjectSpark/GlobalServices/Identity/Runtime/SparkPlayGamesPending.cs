using System;
using System.Collections.Generic;
using ProjectSpark.GlobalServices.PlayerUniverse;
using UnityEngine;

namespace ProjectSpark.GlobalServices.Identity
{
    // One device-local, account-scoped queue. Envelopes are reverified by the caller before dispatch.
    internal sealed class SparkPlayGamesPending
    {
        const int MaxEntries = 32;
        const int MaxEnvelope = 8192;
        const string Prefix = "SparkV13.PlayGames.Pending.";
        readonly string key;
        readonly Payload data;
        readonly List<Entry> entries;
        internal bool NeedsRecovery { get; }
        internal int Count => entries.Count;

        [Serializable] internal sealed class Entry
        {
            public string id, envelope;
            public long nextAttempt;
            public int failures;
        }

        [Serializable] sealed class Payload
        {
            public int schema = 1;
            public List<Entry> entries = new List<Entry>();
            public List<Confirmation> confirmed = new List<Confirmation>();
        }

        [Serializable] sealed class Confirmation
        {
            public string receipt, fingerprint, target, player;
        }

        [Serializable] sealed class Stored
        {
            public string payload, checksum;
        }

        internal SparkPlayGamesPending(string uid)
        {
            key = Key(uid);
            try
            {
                var json = PlayerPrefs.GetString(key, "");
                data = json.Length == 0 ? new Payload() : Read(json);
                entries = data.entries;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is NullReferenceException)
            {
                NeedsRecovery = true;
                data = new Payload();
                entries = data.entries;
            }
        }

        static string Key(string uid) => Prefix + UniverseRules.Hash(uid);

        static Payload Read(string json)
        {
            if (json.Length > MaxEntries * (MaxEnvelope + 512)) throw new FormatException();
            var stored = JsonUtility.FromJson<Stored>(json);
            if (stored?.payload == null || stored.checksum != UniverseRules.Hash(stored.payload)) throw new FormatException();
            var payload = JsonUtility.FromJson<Payload>(stored.payload);
            if (payload?.entries == null || payload.schema != 1 || payload.entries.Count > MaxEntries ||
                payload.confirmed == null || payload.confirmed.Count > 138) throw new FormatException();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in payload.entries)
                if (entry == null || string.IsNullOrEmpty(entry.id) || entry.id.Length > 64 || !seen.Add(entry.id) ||
                    string.IsNullOrEmpty(entry.envelope) || entry.envelope.Length > MaxEnvelope ||
                    entry.failures < 0 || entry.failures > 6 || entry.nextAttempt < 0)
                    throw new FormatException();
            seen.Clear();
            foreach (var confirmation in payload.confirmed)
                if (confirmation == null || string.IsNullOrEmpty(confirmation.receipt) || confirmation.receipt.Length > 64 ||
                    !seen.Add(confirmation.receipt) || !IsHash(confirmation.fingerprint) ||
                    !IsHash(confirmation.target) || !IsHash(confirmation.player))
                    throw new FormatException();
            return payload;
        }

        static bool IsHash(string value) => NativeProgressionV103.ProgressionV103Rules.HashValid(value);

        internal bool HasConfirmation(string id, string targetId, string playerId)
        {
            string fingerprint = UniverseRules.Hash(targetId + "/" + playerId);
            string target = UniverseRules.Hash(targetId);
            string player = UniverseRules.Hash(playerId);
            bool sameTarget = false;
            foreach (var item in data.confirmed)
            {
                if (item.receipt == id && item.fingerprint != fingerprint)
                    throw new IdentityRejected("A confirmed receipt ID conflicts with this achievement.");
                sameTarget |= item.target == target && item.player == player;
            }
            return sameTarget;
        }

        internal void Confirm(Entry entry, string target, string player)
        {
            if (!HasConfirmation(entry.id, target, player))
            {
                if (data.confirmed.Count >= 138) throw new IdentityRejected("The local confirmation ledger needs review.");
                data.confirmed.Add(new Confirmation
                {
                    receipt = entry.id,
                    fingerprint = UniverseRules.Hash(target + "/" + player),
                    target = UniverseRules.Hash(target),
                    player = UniverseRules.Hash(player)
                });
            }
            Remove(entry);
        }

        internal Entry Enqueue(string id, string envelope)
        {
            if (NeedsRecovery) throw new IdentityRejected("The pending Play Games queue needs recovery.");
            foreach (var prior in entries)
            {
                if (prior.id != id) continue;
                if (prior.envelope != envelope) throw new IdentityRejected("A different envelope already uses this receipt ID.");
                return prior;
            }
            if (entries.Count == MaxEntries) throw new IdentityRejected("The Play Games queue is full. Reconnect and retry.");
            var entry = new Entry { id = id, envelope = envelope };
            entries.Add(entry);
            Save();
            return entry;
        }

        internal Entry Next(long now) => entries.Find(entry => entry.nextAttempt <= now);

        internal void Retry(Entry entry, long now)
        {
            entry.failures = Math.Min(6, entry.failures + 1);
            entry.nextAttempt = now + (5L << entry.failures);
            Save();
        }

        internal void Remove(Entry entry)
        {
            entries.Remove(entry);
            Save();
        }

        internal void Recover()
        {
            if (!NeedsRecovery) return;
            // Preserve the damaged value locally for investigation, then permit fresh signed receipts.
            var raw = PlayerPrefs.GetString(key, "");
            if (raw.Length <= MaxEntries * (MaxEnvelope + 512)) PlayerPrefs.SetString(key + ".recovery", raw);
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        internal static void ClearForDeletion(string uid)
        {
            var key = Key(uid);
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key + ".recovery");
            PlayerPrefs.Save();
        }

        void Save()
        {
            var payload = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(key, JsonUtility.ToJson(new Stored
            {
                payload = payload,
                checksum = UniverseRules.Hash(payload)
            }));
            PlayerPrefs.Save();
        }
    }
}
