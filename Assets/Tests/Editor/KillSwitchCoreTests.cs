using System.Linq;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P2004): the pure core of the kill-switch channel (MT contract v1): parse and validate, the generation rule, the merge. Written, NOT run.</summary>
    public class KillSwitchCoreTests
    {
        private static string Json(string flags = "", string env = "release", string gen = "2", string schema = "1", string pub = "\"2026-11-18T12:00:00Z\"") =>
            "{\"schema_version\":" + schema + ",\"environment\":\"" + env + "\",\"generation\":" + gen + ",\"published_at_utc\":" + pub + ",\"flags\":{" + flags + "}}";

        private static KillSwitchCore.Document Ok(string json, string env = "release") { Assert.IsTrue(KillSwitchCore.TryParse(json, env, out var d, out string err), err); return d; }
        private static void Bad(string json, string env = "release") { Assert.IsFalse(KillSwitchCore.TryParse(json, env, out var d, out string err), "expected a rejection: " + json); Assert.IsNull(d); Assert.IsNotEmpty(err); }

        // ----- parse and validate -----

        [Test] public void Parse_AValidDocument_IsAccepted() { var d = Ok(Json("\"sandbox_emergency_off\":true,\"chat\":false")); Assert.AreEqual(2, d.Generation); Assert.AreEqual("release", d.Environment); Assert.AreEqual(2, d.Flags.Count); }
        [Test] public void Parse_AnEmptyFlagsObject_IsValid_AndImposesNothing() { var d = Ok(Json()); Assert.AreEqual(0, d.Flags.Count); }
        [Test] public void Parse_NullEmptyOrMalformedText_IsRejected_NeverThrows() { Bad(null); Bad(""); Bad("   "); Bad("{oops"); Bad("[]"); Bad("{\"schema_version\":1,"); Bad("not json"); Bad(Json() + "x"); }
        [Test] public void Parse_SchemaVersionMustBeExactlyOne() { Bad(Json(schema: "2")); Bad(Json(schema: "0")); Bad(Json(schema: "\"1\"")); Bad(Json(schema: "1.5")); }
        [Test] public void Parse_EnvironmentMustMatchTheBuildChannel() { Bad(Json(env: "staging"), "release"); Bad(Json(env: "release"), "staging"); Ok(Json(env: "staging"), "staging"); Bad(Json(env: "Release")); }
        [Test] public void Parse_GenerationMustBeAPositiveInteger() { Bad(Json(gen: "0")); Bad(Json(gen: "-1")); Bad(Json(gen: "1.5")); Bad(Json(gen: "\"2\"")); Bad(Json(gen: "null")); Ok(Json(gen: "1")); }
        [Test] public void Parse_PublishedAtMustBeAString() { Bad(Json(pub: "5")); Bad(Json(pub: "\"\"")); Ok(Json(pub: "\"2026-01-01T00:00:00Z\"")); }
        [Test] public void Parse_FlagsMustBeAnObject_AndPresent() { Bad("{\"schema_version\":1,\"environment\":\"release\",\"generation\":2,\"published_at_utc\":\"x\"}"); Bad("{\"schema_version\":1,\"environment\":\"release\",\"generation\":2,\"published_at_utc\":\"x\",\"flags\":[]}"); Bad("{\"schema_version\":1,\"environment\":\"release\",\"generation\":2,\"published_at_utc\":\"x\",\"flags\":3}"); }
        [Test] public void Parse_AnUnknownFlagKey_InvalidatesTheWholeDocument() { Bad(Json("\"chat\":false,\"battle_motion_v2\":false")); Bad(Json("\"wallet\":false")); Bad(Json("\"tutorial_encounters_v2\":false")); }
        [Test] public void Parse_ANonRestrictiveValue_InvalidatesTheWholeDocument() { Bad(Json("\"chat\":true")); Bad(Json("\"sandbox_emergency_off\":false")); Bad(Json("\"card_skills\":true,\"chat\":false")); Bad(Json("\"beta_xp_multiplier\":2")); Bad(Json("\"beta_xp_multiplier\":0")); Bad(Json("\"beta_xp_multiplier\":1.5")); }
        [Test] public void Parse_AWrongType_InvalidatesTheWholeDocument() { Bad(Json("\"chat\":\"false\"")); Bad(Json("\"chat\":0")); Bad(Json("\"chat\":null")); Bad(Json("\"sandbox_emergency_off\":\"true\"")); Bad(Json("\"beta_xp_multiplier\":\"1\"")); Bad(Json("\"beta_xp_multiplier\":true")); }
        [Test] public void Parse_ADuplicateKey_IsRejected() { Bad(Json("\"chat\":false,\"chat\":false")); }
        [Test] public void Parse_EveryWhitelistedKey_AcceptsOnlyItsRestrictiveValue() { foreach (var kv in KillSwitchCore.Whitelist) { Ok(Json("\"" + kv.Key + "\":" + kv.Value)); } Assert.AreEqual(15, KillSwitchCore.Whitelist.Count); }
        [Test] public void Parse_AnUnknownTopLevelKey_IsIgnored_ItCannotChangeAnything() { var d = Ok("{\"schema_version\":1,\"environment\":\"release\",\"generation\":3,\"published_at_utc\":\"x\",\"note\":\"hi\",\"flags\":{\"chat\":false}}"); Assert.AreEqual(1, d.Flags.Count); }
        [Test] public void Parse_AByteOrderMarkAndWhitespace_AreTolerated() => Ok("﻿  " + Json("\"chat\":false") + "\n");
        [Test] public void Whitelist_IsExactlyTheContractTable() => CollectionAssert.AreEquivalent(new[] { "sandbox_emergency_off", "social_network", "closed_test_sandbox", "realm", "mail", "guild", "chat", "friends", "safety", "daily_login", "world_map", "card_skills", "building_ladders_v2", "adaptive_enemy_hp", "beta_xp_multiplier" }, KillSwitchCore.Whitelist.Keys.ToArray());
        [Test] public void Urls_AreTheContractUrls_AndTheTimeoutIsFourSeconds() { Assert.AreEqual("https://raw.githubusercontent.com/mod2026/myriad-ops/main/staging.json", KillSwitchCore.UrlFor("staging")); Assert.AreEqual("https://raw.githubusercontent.com/mod2026/myriad-ops/main/release.json", KillSwitchCore.UrlFor("release")); Assert.AreEqual(4, KillSwitchCore.TimeoutSeconds); }

        // ----- the generation rule -----

        [Test] public void Decide_NothingCached_Accepts() => Assert.AreEqual(KillSwitchCore.Decision.Accept, KillSwitchCore.Decide(0, null, 1, "h"));
        [Test] public void Decide_ANewerGeneration_Accepts() => Assert.AreEqual(KillSwitchCore.Decision.Accept, KillSwitchCore.Decide(3, "a", 4, "b"));
        [Test] public void Decide_AnOlderGeneration_IsRejected_ARollbackIsNeverAStaleCacheAccident() => Assert.AreEqual(KillSwitchCore.Decision.RejectOlder, KillSwitchCore.Decide(3, "a", 2, "b"));
        [Test] public void Decide_TheSameGenerationWithTheSameBytes_ChangesNothing() => Assert.AreEqual(KillSwitchCore.Decision.KeepSame, KillSwitchCore.Decide(3, "a", 3, "a"));
        [Test] public void Decide_TheSameGenerationWithDifferentBytes_IsRejected() => Assert.AreEqual(KillSwitchCore.Decision.RejectReusedGeneration, KillSwitchCore.Decide(3, "a", 3, "b"));
        [Test] public void Hash_IsStable_AndDiffersForDifferentBytes() { Assert.AreEqual(KillSwitchCore.HashOf("x"), KillSwitchCore.HashOf("x")); Assert.AreNotEqual(KillSwitchCore.HashOf("x"), KillSwitchCore.HashOf("y")); Assert.AreEqual(64, KillSwitchCore.HashOf("x").Length); }

        // ----- the merge: restrictive only -----

        private static ReleaseFlags.Snapshot AllOn() => new ReleaseFlags.Snapshot { closed_test_sandbox = true, social_network = true, realm = true, mail = true, guild = true, chat = true, friends = true, safety = true, daily_login = true, world_map = true, card_skills = true, building_ladders_v2 = true, adaptive_enemy_hp = true, beta_xp_multiplier = 10, wallet = true, account = true, telemetry = true };

        [Test] public void Apply_AnEmptyDocument_ChangesNothing() { var s = AllOn(); var r = KillSwitchCore.Apply(s, Ok(Json())); Assert.AreEqual(UnityEngine.JsonUtility.ToJson(s), UnityEngine.JsonUtility.ToJson(r)); }
        [Test] public void Apply_ReturnsACopy_TheBundledSnapshotIsNeverMutated() { var s = AllOn(); KillSwitchCore.Apply(s, Ok(Json("\"chat\":false"))); Assert.IsTrue(s.chat); }
        [Test] public void Apply_FalseKeys_TurnTheirFeatureOff_AndLeaveTheRestAlone() { var r = KillSwitchCore.Apply(AllOn(), Ok(Json("\"chat\":false,\"card_skills\":false"))); Assert.IsFalse(r.chat); Assert.IsFalse(r.card_skills); Assert.IsTrue(r.mail); Assert.IsTrue(r.realm); Assert.IsTrue(r.adaptive_enemy_hp); }
        [Test] public void Apply_EveryBooleanKey_ActsOnItsOwnField() { foreach (var kv in KillSwitchCore.Whitelist.Where(k => k.Value == "false")) { var r = KillSwitchCore.Apply(AllOn(), Ok(Json("\"" + kv.Key + "\":false"))); var f = typeof(ReleaseFlags.Snapshot).GetField(kv.Key); Assert.IsNotNull(f, kv.Key); Assert.IsFalse((bool)f.GetValue(r), kv.Key + " is off"); } }
        [Test] public void Apply_EmergencyOff_TurnsTheKillSwitchOn_AndTheModuleGatesCloseWithIt() { var r = KillSwitchCore.Apply(AllOn(), Ok(Json("\"sandbox_emergency_off\":true"))); Assert.IsTrue(r.sandbox_emergency_off); Assert.IsFalse(r.Gate(ReleaseFlags.Module.Chat), "the existing gate honours the emergency flag"); }
        [Test] public void Apply_TheXpMultiplier_CanOnlyFallToOne() { Assert.AreEqual(1, KillSwitchCore.Apply(AllOn(), Ok(Json("\"beta_xp_multiplier\":1"))).beta_xp_multiplier); var one = AllOn(); one.beta_xp_multiplier = 1; Assert.AreEqual(1, KillSwitchCore.Apply(one, Ok(Json("\"beta_xp_multiplier\":1"))).beta_xp_multiplier); }
        [Test] public void Apply_NeverTurnsAnythingOn_ABundledOffFeatureStaysOff() { var off = new ReleaseFlags.Snapshot(); var r = KillSwitchCore.Apply(off, Ok(Json("\"chat\":false,\"card_skills\":false,\"beta_xp_multiplier\":1"))); Assert.IsFalse(r.chat); Assert.IsFalse(r.card_skills); Assert.IsFalse(r.social_network); Assert.IsFalse(r.sandbox_emergency_off); }
        [Test] public void Apply_ANullDocument_IsACopyOfTheBundledFlags() { var s = AllOn(); Assert.AreEqual(UnityEngine.JsonUtility.ToJson(s), UnityEngine.JsonUtility.ToJson(KillSwitchCore.Apply(s, null))); }
        [Test] public void Restricts_ReportsAKeyTheDocumentCarries() { var d = Ok(Json("\"adaptive_enemy_hp\":false")); Assert.IsTrue(KillSwitchCore.Restricts(d, "adaptive_enemy_hp")); Assert.IsFalse(KillSwitchCore.Restricts(d, "chat")); Assert.IsFalse(KillSwitchCore.Restricts(null, "chat")); }
    }
}
