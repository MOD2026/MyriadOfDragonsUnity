using UnityEditor;
using UnityEngine;

/// <summary>
/// Disables per-line stack traces for noisy test logs when explicitly requested.
/// </summary>
[InitializeOnLoad]
internal static class TestRunLogDiet
{
    static TestRunLogDiet()
    {
        foreach (string arg in System.Environment.GetCommandLineArgs())
        {
            if (arg == "-test-log-diet")
            {
                Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
                Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
                break;
            }
        }
    }
}
