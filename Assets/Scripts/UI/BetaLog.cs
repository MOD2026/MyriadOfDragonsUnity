using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-1585 (P1585): the closed-beta checkpoints as ONE-LINE log entries with the common prefix [BETA] ("[BETA] event=name key=value ..."), read from Player.log. Local only: no network, no personal data (no names, ids of accounts or devices), and no behaviour change: it only writes a line.</summary>
    public static class BetaLog
    {
        public const string Prefix = "[BETA] ";
        public static string Line(string eventName, string detail) => Prefix + "event=" + eventName + (string.IsNullOrEmpty(detail) ? string.Empty : " " + detail);
        public static void Event(string eventName, string detail = null) { Debug.Log(Line(eventName, detail)); }
    }
}
