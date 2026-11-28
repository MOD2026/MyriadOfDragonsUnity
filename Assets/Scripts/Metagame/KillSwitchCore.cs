using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>
    /// CR-1988 (P2004): the PURE core of the closed-beta kill-switch override channel (MT contract v1, docs/BETA_BACKEND_OWNER_PLAN_2026-11-18.md section 1, branch codex/mt-p1993). A remote document can only make the build MORE restrictive:
    /// it can never enable a bundled-off feature, raise a multiplier, or add a key outside the whitelist. This file has no network, no file and no clock: parse and validate the document, decide whether to accept it against the cache, and apply it to a flags snapshot.
    /// </summary>
    public static class KillSwitchCore
    {
        public const int SchemaVersion = 1, TimeoutSeconds = 4;
        public const string StagingUrl = "https://raw.githubusercontent.com/mod2026/myriad-ops/main/staging.json", ReleaseUrl = "https://raw.githubusercontent.com/mod2026/myriad-ops/main/release.json";
        public const string Staging = "staging", Release = "release", CacheFileName = "flags_cache.json";

        /// <summary>The ONLY accepted restrictive value per remote key (contract v1). "true" = boolean true, "false" = boolean false, "1" = the integer 1.</summary>
        public static readonly IReadOnlyDictionary<string, string> Whitelist = new Dictionary<string, string>
        {
            { "sandbox_emergency_off", "true" }, { "social_network", "false" }, { "closed_test_sandbox", "false" }, { "realm", "false" }, { "mail", "false" }, { "guild", "false" }, { "chat", "false" }, { "friends", "false" },
            { "safety", "false" }, { "daily_login", "false" }, { "world_map", "false" }, { "card_skills", "false" }, { "building_ladders_v2", "false" }, { "adaptive_enemy_hp", "false" }, { "beta_xp_multiplier", "1" },
        };

        public sealed class Document
        {
            public int SchemaVersion; public string Environment, PublishedAtUtc; public long Generation;
            /// <summary>The restrictive entries, key to the accepted restrictive value text ("true", "false" or "1").</summary>
            public readonly Dictionary<string, string> Flags = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        public static string UrlFor(string channel) => channel == Staging ? StagingUrl : ReleaseUrl;

        // ---------------- parse and validate (the whole document is valid or it is ignored) ----------------

        /// <summary>Parses and fully validates a document for a build channel. False (with a reason) for anything outside the contract; the caller must then keep what it has.</summary>
        public static bool TryParse(string json, string expectedEnvironment, out Document doc, out string error)
        {
            doc = null; error = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "empty document"; return false; }
            if (!MiniJson.TryParse(json, out object root) || !(root is Dictionary<string, object> top)) { error = "not a JSON object"; return false; }
            if (!top.TryGetValue("schema_version", out object sv) || !IsInteger(sv, out long schema) || schema != SchemaVersion) { error = "schema_version must be 1"; return false; }
            if (!top.TryGetValue("environment", out object env) || !(env is string envText) || envText != expectedEnvironment) { error = "environment does not match the build channel"; return false; }
            if (!top.TryGetValue("generation", out object gen) || !IsInteger(gen, out long generation) || generation < 1) { error = "generation must be a positive integer"; return false; }
            if (!top.TryGetValue("published_at_utc", out object pub) || !(pub is string pubText) || pubText.Length == 0) { error = "published_at_utc must be a string"; return false; }
            if (!top.TryGetValue("flags", out object flagsObj) || !(flagsObj is Dictionary<string, object> flags)) { error = "flags must be an object"; return false; }
            var d = new Document { SchemaVersion = (int)schema, Environment = envText, Generation = generation, PublishedAtUtc = pubText };
            foreach (KeyValuePair<string, object> kv in flags)
            {
                if (!Whitelist.TryGetValue(kv.Key, out string only)) { error = "unknown flag key " + kv.Key; return false; }
                if (!MatchesRestrictiveValue(kv.Value, only)) { error = "flag " + kv.Key + " is not the restrictive value " + only; return false; }
                d.Flags[kv.Key] = only;
            }
            doc = d; return true;
        }

        private static bool IsInteger(object v, out long value)
        {
            value = 0;
            if (!(v is double dv)) return false;
            if (dv != Math.Floor(dv) || dv < 0 || dv > 1e15) return false;
            value = (long)dv; return true;
        }

        private static bool MatchesRestrictiveValue(object v, string only)
        {
            switch (only)
            {
                case "true": return v is bool b1 && b1;
                case "false": return v is bool b2 && !b2;
                case "1": return v is double d && d == 1d;
                default: return false;
            }
        }

        // ---------------- the cache decision (generation rule) ----------------

        public enum Decision { Accept, KeepSame, RejectOlder, RejectReusedGeneration }

        /// <summary>
        /// The generation rule. <paramref name="cachedGeneration"/> 0 = nothing cached. A NEWER generation is accepted (persist it); the SAME generation with the same bytes changes nothing; an OLDER generation is a rollback and is rejected; the SAME generation with different bytes is rejected
        /// (removing a restriction needs a newer generation: rollback is an explicit audited publish, never a stale-cache accident).
        /// </summary>
        public static Decision Decide(long cachedGeneration, string cachedHash, long incomingGeneration, string incomingHash)
        {
            if (cachedGeneration <= 0) return Decision.Accept;
            if (incomingGeneration > cachedGeneration) return Decision.Accept;
            if (incomingGeneration < cachedGeneration) return Decision.RejectOlder;
            return string.Equals(cachedHash, incomingHash, StringComparison.Ordinal) ? Decision.KeepSame : Decision.RejectReusedGeneration;
        }

        public static string HashOf(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                var sb = new StringBuilder(h.Length * 2); foreach (byte b in h) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture)); return sb.ToString();
            }
        }

        // ---------------- apply (the merge): restrictive only ----------------

        /// <summary>A COPY of <paramref name="bundled"/> with the document's restrictions applied. A key the document does not carry keeps its bundled value; a value can only go toward OFF (false) or, for sandbox_emergency_off, toward ON; the XP multiplier can only fall to 1.</summary>
        public static ReleaseFlags.Snapshot Apply(ReleaseFlags.Snapshot bundled, Document doc)
        {
            ReleaseFlags.Snapshot s = JsonUtility.FromJson<ReleaseFlags.Snapshot>(JsonUtility.ToJson(bundled ?? new ReleaseFlags.Snapshot()));
            if (doc == null) return s;
            foreach (string key in doc.Flags.Keys)
            {
                switch (key)
                {
                    case "sandbox_emergency_off": s.sandbox_emergency_off = true; break;
                    case "social_network": s.social_network = false; break;
                    case "closed_test_sandbox": s.closed_test_sandbox = false; break;
                    case "realm": s.realm = false; break;
                    case "mail": s.mail = false; break;
                    case "guild": s.guild = false; break;
                    case "chat": s.chat = false; break;
                    case "friends": s.friends = false; break;
                    case "safety": s.safety = false; break;
                    case "daily_login": s.daily_login = false; break;
                    case "world_map": s.world_map = false; break;
                    case "card_skills": s.card_skills = false; break;
                    case "building_ladders_v2": s.building_ladders_v2 = false; break;
                    case "adaptive_enemy_hp": s.adaptive_enemy_hp = false; break;
                    case "beta_xp_multiplier": s.beta_xp_multiplier = Math.Min(s.beta_xp_multiplier, 1); break;
                }
            }
            return s;
        }

        /// <summary>True when the document restricts this key (used where a local override would otherwise win in a release build).</summary>
        public static bool Restricts(Document doc, string key) => doc != null && doc.Flags.ContainsKey(key);
    }

    /// <summary>A tiny strict JSON reader for the kill-switch document: objects, strings, numbers, true, false, null. Arrays are rejected (the contract has none). Returns Dictionary, string, double, bool or null.</summary>
    internal static class MiniJson
    {
        public static bool TryParse(string text, out object value)
        {
            value = null;
            try { int i = 0; SkipWs(text, ref i); object v = ReadValue(text, ref i); SkipWs(text, ref i); if (i != text.Length) return false; value = v; return true; }
            catch (FormatException) { return false; }
        }

        private static void SkipWs(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n' || s[i] == '﻿')) i++; }

        private static object ReadValue(string s, ref int i)
        {
            if (i >= s.Length) throw new FormatException();
            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (c == 't') { Expect(s, ref i, "true"); return true; }
            if (c == 'f') { Expect(s, ref i, "false"); return false; }
            if (c == 'n') { Expect(s, ref i, "null"); return null; }
            if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber(s, ref i);
            throw new FormatException();
        }

        private static void Expect(string s, ref int i, string word) { if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw new FormatException(); i += word.Length; }

        private static object ReadNumber(string s, ref int i)
        {
            int start = i; if (s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) throw new FormatException();
            return d;
        }

        private static string ReadString(string s, ref int i)
        {
            i++; var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException();
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break; case '\\': sb.Append('\\'); break; case '/': sb.Append('/'); break; case 'n': sb.Append('\n'); break; case 't': sb.Append('\t'); break; case 'r': sb.Append('\r'); break; case 'b': sb.Append('\b'); break; case 'f': sb.Append('\f'); break;
                    case 'u': if (i + 4 > s.Length) throw new FormatException(); sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: throw new FormatException();
                }
            }
            throw new FormatException();
        }

        private static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(s, ref i); if (i >= s.Length || s[i] != '"') throw new FormatException();
                string key = ReadString(s, ref i); SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException(); i++; SkipWs(s, ref i);
                if (d.ContainsKey(key)) throw new FormatException();      // a duplicate key is ambiguous: reject the document
                d[key] = ReadValue(s, ref i); SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException();
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new FormatException();
            }
        }
    }
}
