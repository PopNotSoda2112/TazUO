#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassicUO.Game;
using ClassicUO.Game.Managers.Hotkeys;
using ClassicUO.Utility.Logging;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>The script window's file work, on the same scripts as <see cref="LegionScripting.LoadedScripts"/></summary>
/// <param name="world">The world new scripts run in</param>
public sealed class StepScriptStore(World world)
{
    /// <summary>The folder new recordings go in, below the scripts folder</summary>
    public const string FOLDER = "Recorded";

    private const string EXTENSION = ".py";
    private const string TEMPORARY = ".new";

    /// <summary>The scripts that can be shown, those made of steps first and then by name</summary>
    /// <returns>A new list</returns>
    public static List<ScriptFile> List()
    {
        return
        [
            .. LegionScripting.LoadedScripts
                .OrderByDescending(script => StepScriptFile.HasSteps(script.FileContents))
                .ThenBy(NameOf, StringComparer.CurrentCultureIgnoreCase)
        ];
    }

    /// <summary>A script's name without its extension</summary>
    /// <param name="script">The script</param>
    /// <returns>The name</returns>
    public static string NameOf(ScriptFile script) => Path.GetFileNameWithoutExtension(script.FileName);

    /// <summary>Makes a script without steps</summary>
    /// <param name="name">The start of its name; a number follows it</param>
    /// <returns>The script, or null when it couldn't be written</returns>
    public ScriptFile? Create(string name)
    {
        string folder = Path.Combine(LegionScripting.ScriptPath, FOLDER);
        int number = 1;

        while (File.Exists(Path.Combine(folder, $"{name} {number}{EXTENSION}")))
            number++;

        string path = Path.Combine(folder, $"{name} {number}{EXTENSION}");

        try
        {
            Directory.CreateDirectory(folder);
            var steps = new ScriptSteps();
            Write(path, StepScriptFile.Join(StepScriptWriter.Write(steps, StepDescriber.Words()), steps));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't make the script '{path}': {e.Message}");

            return null;
        }

        var script = new ScriptFile(world, folder, Path.GetFileName(path));
        LegionScripting.LoadedScripts.Add(script);

        return script;
    }

    /// <summary>Reads a script's file</summary>
    /// <param name="script">The script</param>
    /// <returns>Its contents, with \n between lines</returns>
    public static string Read(ScriptFile script) => string.Join("\n", script.ReadFromFile() ?? []).TrimEnd();

    /// <summary>Writes steps to their script</summary>
    /// <param name="script">The script</param>
    /// <param name="steps">The steps</param>
    /// <param name="written">What <see cref="Read"/> gives until something else changes the file</param>
    /// <returns>False when the file couldn't be written</returns>
    public static bool Save(ScriptFile script, ScriptSteps steps, out string written)
    {
        written = string.Empty;
        string contents = StepScriptFile.Join(StepScriptWriter.Write(steps, StepDescriber.Words()), steps);

        try
        {
            Write(script.FullPath, contents);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't save the script '{script.FullPath}': {e.Message}");

            return false;
        }

        // What was written rather than what is there now, so that a change made in between is noticed next time
        written = contents.TrimEnd();
        script.FileContents = script.ReadFromFile();

        return true;
    }

    /// <summary>Gives a script another name. Its hotkey and automatic start go with it.</summary>
    /// <param name="script">The script</param>
    /// <param name="name">A name <see cref="Game.Managers.MapEditing.TemplateStore.IsValidName"/> accepts</param>
    /// <returns>False when the name is taken, or the file can't be renamed</returns>
    public static bool Rename(ScriptFile script, string name)
    {
        string fileName = name + Path.GetExtension(script.FileName);
        string path = Path.Combine(Path.GetDirectoryName(script.FullPath) ?? string.Empty, fileName);

        if (path == script.FullPath)
            return true;

        // Changing only capitals finds the script itself where capitals don't count
        if (File.Exists(path) && !path.Equals(script.FullPath, StringComparison.OrdinalIgnoreCase))
            return false;

        HotkeyBinding hotkey = ScriptHotkeysManager.GetBinding(script).Clone();
        bool everyone = LegionScripting.AutoLoadEnabled(script, true);
        bool character = LegionScripting.AutoLoadEnabled(script, false);

        try
        {
            File.Move(script.FullPath, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't rename the script '{script.FullPath}': {e.Message}");

            return false;
        }

        Forget(script);
        script.FullPath = path;
        script.FileName = fileName;

        if (hotkey.IsTriggerable)
            ScriptHotkeysManager.SetBinding(script, hotkey);

        if (everyone)
            LegionScripting.SetAutoPlay(script, true, true);

        if (character)
            LegionScripting.SetAutoPlay(script, false, true);

        return true;
    }

    /// <summary>Removes a script for good</summary>
    /// <param name="script">The script</param>
    /// <returns>Whether its file is gone</returns>
    public static bool Delete(ScriptFile script)
    {
        try
        {
            File.Delete(script.FullPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't delete the script '{script.FullPath}': {e.Message}");

            return false;
        }

        if (script.IsPlaying)
            LegionScripting.StopScript(script);

        Forget(script);
        LegionScripting.LoadedScripts.Remove(script);

        return true;
    }

    private static void Forget(ScriptFile script)
    {
        ScriptHotkeysManager.ClearBinding(script);

        if (LegionScripting.AutoLoadEnabled(script, true))
            LegionScripting.SetAutoPlay(script, true, false);

        if (LegionScripting.AutoLoadEnabled(script, false))
            LegionScripting.SetAutoPlay(script, false, false);
    }

    // Beside the script rather than in the temporary folder, since a move is only whole within one disk
    private static void Write(string path, string contents)
    {
        File.WriteAllText(path + TEMPORARY, contents);
        File.Move(path + TEMPORARY, path, true);
    }
}
