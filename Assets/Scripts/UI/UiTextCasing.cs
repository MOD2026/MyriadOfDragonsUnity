using System.Globalization;

/// <summary>MT-124: upper-casing for screen text. In Turkish the lower-case "i" capitalises to a dotted "İ" (and "ı" to "I"); ToUpperInvariant would turn every "i" into a plain "I", which is a different letter.
/// This does not use the device culture (so it cannot depend on the phone's globalization data): in Turkish it maps i to İ first and then upper-cases invariantly, everywhere else it is ToUpperInvariant.
/// Strings the translator already wrote in capitals are unchanged by it (İ and I are already upper case).</summary>
public static class UiTextCasing
{
    public static string UpperForUi(this string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string language = MyriadOfDragons.UI.StringTable.Current;
        if (language == "tr" || language == "az") text = text.Replace('i', '\u0130').Replace('\u0131', 'I');
        return text.ToUpperInvariant();
    }
}
