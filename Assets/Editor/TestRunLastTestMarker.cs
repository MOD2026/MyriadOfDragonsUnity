using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// Writes the full name of the test that just started to the file named by the <c>-lastTestFile</c> command-line argument
    /// (set by tools/run_editmode_tests.ps1). The Editor log is buffered, so after a killed run it can end well before the real last
    /// step; this one-line file is rewritten at every test start and answers "which test was running". No argument = no-op, so an
    /// interactive editor session is unaffected.
    /// </summary>
    [InitializeOnLoad]
    public static class TestRunLastTestMarker
    {
        static TestRunLastTestMarker()
        {
            string path = ArgValue("-lastTestFile");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                string full = Path.IsPathRooted(path) ? path : Path.Combine(Directory.GetCurrentDirectory(), path);
                var api = ScriptableObject.CreateInstance<TestRunnerApi>();
                api.RegisterCallbacks(new Marker(full));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TestRunLastTestMarker] could not register: " + e.Message);
            }
        }

        private static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private sealed class Marker : ICallbacks
        {
            private readonly string _path;
            public Marker(string path) { _path = path; }

            public void RunStarted(ITestAdaptor testsToRun) => Write("RUN STARTED");
            public void RunFinished(ITestResultAdaptor result) => Write("RUN FINISHED");
            public void TestStarted(ITestAdaptor test) { if (test != null && !test.IsSuite) Write(test.FullName); }
            public void TestFinished(ITestResultAdaptor result) { }

            private void Write(string text)
            {
                try { File.WriteAllText(_path, DateTime.UtcNow.ToString("O") + "\t" + text + Environment.NewLine); }
                catch (Exception) { /* a marker must never fail a run */ }
            }
        }
    }
}
