#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>
/// Keeps steps inside the script written from them, as comments at its end. The comments carry a fingerprint of the
/// code, so steps that no longer match a script changed by hand are never used to overwrite it.
/// </summary>
public static class StepScriptFile
{
    private const string HEADER = "# --- Steps for the script window, version 1: ";
    private const string LINE = "#| ";
    private const int LINE_LENGTH = 110;

    /// <summary>Puts code and steps in one text</summary>
    /// <param name="code">What <see cref="StepScriptWriter"/> wrote</param>
    /// <param name="steps">The steps it was written from</param>
    /// <returns>The file's contents</returns>
    public static string Join(string code, ScriptSteps steps)
    {
        code = Trimmed(code);
        var file = new StringBuilder(code);
        file.Append("\n\n").Append(HEADER).Append(Fingerprint(code)).Append('\n');
        string json = steps.ToJson();

        for (int start = 0; start < json.Length; start += LINE_LENGTH)
            file.Append(LINE).Append(json, start, Math.Min(LINE_LENGTH, json.Length - start)).Append('\n');

        return file.ToString();
    }

    /// <summary>Whether a script was made of steps, even if it has been changed by hand since</summary>
    /// <param name="lines">The file's lines</param>
    /// <returns>True when it holds steps</returns>
    public static bool HasSteps(IEnumerable<string>? lines)
    {
        foreach (string line in lines ?? [])
        {
            if (line.StartsWith(HEADER, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Reads the steps of a script</summary>
    /// <param name="contents">The file's contents</param>
    /// <returns>The steps, or null for a script that was written or changed by hand</returns>
    public static ScriptSteps? Read(string contents)
    {
        contents = contents.ReplaceLineEndings("\n");
        int header = contents.LastIndexOf("\n" + HEADER, StringComparison.Ordinal);

        if (header < 0)
            return null;

        string[] lines = contents[(header + 1)..].TrimEnd().Split('\n');

        if (lines[0][HEADER.Length..].Trim() != Fingerprint(Trimmed(contents[..header])))
            return null;

        var json = new StringBuilder();

        for (int i = 1; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(LINE, StringComparison.Ordinal))
                return null;

            json.Append(lines[i], LINE.Length, lines[i].Length - LINE.Length);
        }

        return ScriptSteps.FromJson(json.ToString());
    }

    private static string Trimmed(string code) => code.ReplaceLineEndings("\n").TrimEnd();

    private static string Fingerprint(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)))[..16];
}
