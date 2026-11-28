using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;

// CR-1988 (P2114): every test in this assembly starts and ends with NO saved Deck-builder lineup. A saved lineup (FormationSession, persisted by FormationSessionPersistence in persistentDataPath/formation_session.json) is loaded at match start, pre-placed by GameBootstrap.ApplySessionLineup,
// and then ShouldOfferAutoFormation() is false (a lane is occupied) so the AUTO formation does nothing: a full-match test then fights with the saved squad (VS P2106: one unit). Applied to the whole assembly, so no test class depends on machine state.
[assembly: MyriadOfDragons.Tests.FormationSessionIsolation]

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Per-test isolation of the saved formation lineup, a detector that NAMES any test that leaves one behind, and (at the end of the whole assembly run) the restore of the developer's own lineup file. One attribute, no SetUpFixture: the namespace already has one (LegacyQuestsLayoutFixture) and NUnit allows one per namespace.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class FormationSessionIsolationAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test | ActionTargets.Suite;

        private static bool IsAssembly(ITest test) => test.IsSuite && test.TypeInfo == null && test.Name != null && test.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);      // the assembly suite is the only suite without a type and named like the dll

        public void BeforeTest(ITest test)
        {
            if (IsAssembly(test)) FormationSessionIsolation.RememberOriginal();
            else if (!test.IsSuite) FormationSessionIsolation.Reset();
        }

        public void AfterTest(ITest test)
        {
            if (IsAssembly(test))
            {
                FormationSessionIsolation.RestoreOriginal();
                if (FormationSessionIsolation.Writers.Count > 0)
                    Debug.Log("[FormationSession] tests that left a saved lineup (file " + FormationSessionIsolation.Path + "): " + string.Join(" | ", FormationSessionIsolation.Writers));
            }
            else if (!test.IsSuite)
            {
                if (FormationSessionIsolation.FileExists()) FormationSessionIsolation.Writers.Add(test.FullName);      // the test (or a presenter it drove) wrote a lineup
                FormationSessionIsolation.Reset();
            }
        }
    }

    public static class FormationSessionIsolation
    {
        /// <summary>Where the lineup is persisted: Application.persistentDataPath/formation_session.json (FormationSessionPersistence.cs).</summary>
        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, "formation_session.json");
        public static readonly List<string> Writers = new List<string>();
        private static byte[] _original; private static bool _remembered;

        public static bool FileExists() { try { return File.Exists(Path); } catch (Exception) { return false; } }

        public static void RememberOriginal()
        {
            if (_remembered) return; _remembered = true;
            try { _original = File.Exists(Path) ? File.ReadAllBytes(Path) : null; } catch (Exception) { _original = null; }
        }

        /// <summary>No in-memory lineup and no persisted one: the next match starts with an empty board.</summary>
        public static void Reset()
        {
            RememberOriginal();
            try { if (File.Exists(Path)) File.Delete(Path); } catch (Exception) { }
            FormationSession.Clear();
        }

        public static void RestoreOriginal()
        {
            try { if (_original != null) File.WriteAllBytes(Path, _original); else if (File.Exists(Path)) File.Delete(Path); } catch (Exception) { }
            FormationSession.Clear();
        }
    }
}
