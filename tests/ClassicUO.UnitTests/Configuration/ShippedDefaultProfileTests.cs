#nullable enable
using System;
using System.IO;
using System.Text.Json.Nodes;
using ClassicUO.Configuration;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Configuration;

/// <summary>A server's shipped starting profile seeds only new characters, and never replaces a player's files</summary>
public class ShippedDefaultProfileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ShippedDefaultProfileTests-" + Guid.NewGuid().ToString("N"));
    private readonly string _profiles;
    private readonly string _character;
    private readonly string _shipped;

    public ShippedDefaultProfileTests()
    {
        _profiles = Path.Combine(_root, "Profiles");
        _character = Path.Combine(_profiles, "account", "server", "character");
        _shipped = Path.Combine(_root, ShippedDefaultProfile.FOLDER_NAME);
        Directory.CreateDirectory(_character);
        Directory.CreateDirectory(_shipped);
        File.WriteAllText(Path.Combine(_shipped, "profile.json"), "{ \"show_info_bar\": true }");
        File.WriteAllText(Path.Combine(_shipped, "gumps.xml"), "<gumps />");
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Seed_CopiesTheShippedFilesIntoANewCharactersFolder()
    {
        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeTrue();

        Settings()["show_info_bar"]!.GetValue<bool>().Should().BeTrue();
        File.Exists(Path.Combine(_character, "gumps.xml")).Should().BeTrue();
        File.Exists(Path.Combine(_character, "profile.json.tmp")).Should().BeFalse();
    }

    [Fact]
    public void Seed_LeavesACharacterWithASavedProfileAlone()
    {
        File.WriteAllText(Path.Combine(_character, "profile.json"), "{}");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        File.ReadAllText(Path.Combine(_character, "profile.json")).Should().Be("{}");
        File.Exists(Path.Combine(_character, "gumps.xml")).Should().BeFalse();
    }

    [Fact]
    public void Seed_LeavesACharacterWithOnlyAProfileBackupAlone()
    {
        Directory.CreateDirectory(Path.Combine(_character, "backups"));
        File.WriteAllText(Path.Combine(_character, "backups", "profile.json.1"), "{}");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        Directory.GetFiles(_character).Should().BeEmpty();
    }

    [Fact]
    public void Seed_LetsThePlayersOwnDefaultWinWhenItSetsAShippedKey()
    {
        File.WriteAllText(Path.Combine(_profiles, "default.json"), "{ \"show_info_bar\": false, \"enable_sound\": true }");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        Directory.GetFiles(_character).Should().BeEmpty();
    }

    [Fact]
    public void Seed_MergesAPartialPlayerDefaultThatSetsNoShippedKey()
    {
        File.WriteAllText(Path.Combine(_profiles, "default.json"), "{ \"enable_pathfind\": false }");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeTrue();

        JsonObject settings = Settings();
        settings["show_info_bar"]!.GetValue<bool>().Should().BeTrue();
        settings["enable_pathfind"]!.GetValue<bool>().Should().BeFalse();
        File.Exists(Path.Combine(_character, "gumps.xml")).Should().BeTrue();
    }

    [Fact]
    public void Seed_NeverReplacesAFileTheFolderAlreadyHas()
    {
        File.WriteAllText(Path.Combine(_character, "gumps.xml"), "<gumps><gump /></gumps>");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeTrue();

        File.ReadAllText(Path.Combine(_character, "gumps.xml")).Should().Be("<gumps><gump /></gumps>");
        File.Exists(Path.Combine(_character, "profile.json")).Should().BeTrue();
    }

    [Fact]
    public void Seed_WritesNoProfileWhenAnotherFileFailsToCopy()
    {
        // A folder where hotkeys.json should go makes its copy fail
        File.WriteAllText(Path.Combine(_shipped, "hotkeys.json"), "{}");
        Directory.CreateDirectory(Path.Combine(_character, "hotkeys.json"));

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        File.Exists(Path.Combine(_character, "profile.json")).Should().BeFalse();
    }

    [Fact]
    public void Seed_ShrugsOffAnUnreadablePlayerDefault()
    {
        File.WriteAllText(Path.Combine(_profiles, "default.json"), "not json");

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        Directory.GetFiles(_character).Should().BeEmpty();
    }

    [Fact]
    public void Seed_DoesNothingWithoutAShippedFolder()
    {
        Directory.Delete(_shipped, true);

        ShippedDefaultProfile.Seed(_character, _profiles, _shipped).Should().BeFalse();

        Directory.GetFiles(_character).Should().BeEmpty();
    }

    private JsonObject Settings() => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(_character, "profile.json")))!;
}
