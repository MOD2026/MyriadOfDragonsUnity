using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// Regenerates / checks the committed combat-ruleset lock (Assets/Resources/Data/BattleRuleset/battle_ruleset_lock.json).
    ///
    ///   Unity -batchmode -nographics -projectPath &lt;proj&gt; -logFile &lt;log&gt;
    ///         -executeMethod MyriadOfDragons.Editor.BattleRulesetLockTool.Regenerate     (write the lock)
    ///         -executeMethod MyriadOfDragons.Editor.BattleRulesetLockTool.Check          (report only)
    ///
    /// Regenerate REFUSES (exit 3) when the lock already names the current ruleset but a fingerprint differs: that is a
    /// combat-affecting change with no bump. Increment BattleAttestationRuleset.Revision (and Current) first, then regenerate.
    /// There is deliberately no override flag. Exit: 0 written/ok, 3 refused or mismatch, 1 unexpected error.
    /// </summary>
    public static class BattleRulesetLockTool
    {
        [MenuItem("Myriad/Battle/Regenerate ruleset lock")]
        public static void RegenerateFromMenu() => Run(write: true, exitProcess: false);

        public static void Regenerate() => Run(write: true, exitProcess: true);
        public static void Check() => Run(write: false, exitProcess: true);

        private static void Run(bool write, bool exitProcess)
        {
            GameObject dbHost = null;
            int code = 0;
            try
            {
                string root = Path.GetDirectoryName(Application.dataPath);
                dbHost = new GameObject("RulesetLockCardDatabase");
                var db = dbHost.AddComponent<CardDatabase>();
                db.Initialize();
                db = CardDatabase.Instance;

                BattleRulesetIdentity now = BattleRulesetIdentity.Compute(BattleAttestationRuleset.Current, db.AllCards,
                    AvatarSpell.CreatePhase1Catalog(), BattleRulesetFingerprints.ReadCombatSources(root));
                string lockPath = Path.Combine(root, BattleRulesetFingerprints.LockRelativeFilePath.Replace('/', Path.DirectorySeparatorChar));
                BattleRulesetIdentity locked = File.Exists(lockPath) ? JsonUtility.FromJson<BattleRulesetIdentity>(File.ReadAllText(lockPath)) : null;
                var problems = locked == null ? new System.Collections.Generic.List<string> { "NO_LOCK" } : now.Diff(locked);

                if (problems.Count == 0)
                {
                    Debug.Log("[BattleRulesetLockTool] lock is current: " + BattleAttestationRuleset.Current + " composite=" + now.Composite());
                }
                else if (!write)
                {
                    Debug.LogError("[BattleRulesetLockTool] MISMATCH: " + string.Join(", ", problems));
                    code = 3;
                }
                else if (locked != null && locked.ruleset == now.ruleset)
                {
                    Debug.LogError("[BattleRulesetLockTool] REFUSED: combat content changed (" + string.Join(", ", problems) +
                                   ") but BattleAttestationRuleset is still '" + now.ruleset + "'. Bump Revision (and Current) first.");
                    code = 3;
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(lockPath));
                    File.WriteAllText(lockPath, JsonUtility.ToJson(now, true) + "\n", new UTF8Encoding(false));
                    AssetDatabase.Refresh();
                    Debug.Log("[BattleRulesetLockTool] wrote lock for " + now.ruleset + " composite=" + now.Composite() + " (" + string.Join(", ", problems) + ")");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError("[BattleRulesetLockTool] " + e.GetType().Name + ": " + e.Message);
                code = 1;
            }
            finally
            {
                if (dbHost != null) Object.DestroyImmediate(dbHost);
            }
            if (exitProcess) EditorApplication.Exit(code);
        }
    }
}
