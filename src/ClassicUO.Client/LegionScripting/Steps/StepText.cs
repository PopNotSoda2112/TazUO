#nullable enable
using System.Text.RegularExpressions;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>Tidies text taken from the server's windows</summary>
public static partial class StepText
{
    /// <summary>Takes out formatting</summary>
    /// <param name="text">Text that may hold HTML tags</param>
    /// <returns>The words on one line</returns>
    public static string WithoutTags(string text) => Spaces().Replace(Tags().Replace(text, " "), " ").Trim();

    [GeneratedRegex("<[^<>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
