namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Player-facing status for backend calls. Raw exception text, error codes, "null response" and instance ids are
    /// diagnostics and never reach a label; the underlying result objects (errorCode etc.) are unchanged for callers/logging.
    /// </summary>
    public static class ServiceStatusCopy
    {
        public static string Unavailable => StringTable.T("servicestatuscopy.unavailable_right_now_try_again_late", "We can't connect right now. Check your connection and try again.");

        /// <summary>True when the text carries developer-only content that must not be drawn.</summary>
        public static bool LooksLikeDiagnostic(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.Contains("null response") || text.Contains("errorCode") || text.Contains("Exception")
                || text.Contains("[runtime]") || text.Contains("(shell)") || text.Contains("placeholder")
                || text.Contains("_NOT_FOUND") || text.Contains("CLIENT_EXCEPTION") || text.Contains("pending-instance")
                || text.Contains("endpoint");
        }
    }
}
