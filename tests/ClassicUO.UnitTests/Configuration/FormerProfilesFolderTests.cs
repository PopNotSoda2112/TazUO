#nullable enable
using System;
using System.IO;
using ClassicUO.Configuration;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Configuration;

/// <summary>Profiles an older client saved in its own Data/Profiles reach the folder our launcher names, once</summary>
public class FormerProfilesFolderTests : IDisposable
{
    private static readonly DateTime _early = new(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _late = _early.AddDays(30);

    private readonly string _data = Path.Combine(Path.GetTempPath(), "FormerProfilesFolderTests-" + Guid.NewGuid().ToString("N"));
    private readonly string _former;
    private readonly string _current;

    public FormerProfilesFolderTests()
    {
        _former = Path.Combine(_data, "TazUO", "Data", "Profiles");
        _current = Path.Combine(_data, "PlayerData", "Profiles");
        Write("defaults", _early, _current, "default.json");
        Write("mine", _late, _former, "account", "Shard", "Hero", "profile.json");
        Write("backup", _early, _former, "account", "Shard", "Hero", "backups", "profile.json.1");
        Write("last", _late, _former, "lastcharacter.json");
    }

    public void Dispose() => Directory.Delete(_data, true);

    [Fact]
    public void CarryOver_CopiesProfilesAndKeepsTheOriginals()
    {
        FormerProfilesFolder.CarryOver(_former, _current).Should().BeTrue();

        Read(_current, "account", "Shard", "Hero", "profile.json").Should().Be("mine");
        Read(_current, "account", "Shard", "Hero", "backups", "profile.json.1").Should().Be("backup");
        Read(_current, "default.json").Should().Be("defaults");
        Read(_former, "account", "Shard", "Hero", "profile.json").Should().Be("mine");
    }

    [Fact]
    public void CarryOver_HappensOnce()
    {
        FormerProfilesFolder.CarryOver(_former, _current);
        Write("later", _late.AddDays(1), _former, "account", "Shard", "Hero", "profile.json");

        FormerProfilesFolder.CarryOver(_former, _current).Should().BeFalse();

        Read(_current, "account", "Shard", "Hero", "profile.json").Should().Be("mine");
    }

    [Fact]
    public void CarryOver_SetsAsideAnOlderProfile()
    {
        Write("first start", _early, _current, "account", "Shard", "Hero", "profile.json");

        FormerProfilesFolder.CarryOver(_former, _current);

        Read(_current, "account", "Shard", "Hero", "profile.json").Should().Be("mine");
        Read(_current, "account", "Shard", "Hero", RenamedServerData.REPLACED_FOLDER, "profile.json").Should().Be("first start");
    }

    [Fact]
    public void CarryOver_KeepsAProfileSavedLater()
    {
        Write("in use", _late.AddDays(1), _current, "account", "Shard", "Hero", "profile.json");

        FormerProfilesFolder.CarryOver(_former, _current).Should().BeTrue();

        Read(_current, "account", "Shard", "Hero", "profile.json").Should().Be("in use");
    }

    [Fact]
    public void CarryOver_FinishesACopyThatWasCutShort()
    {
        string staging = Path.Combine(_current, "account", "Shard", "Hero") + RenamedServerData.STAGING_SUFFIX;
        Write("half", _late, staging, "profile.json");
        Write("first start", _early, staging, RenamedServerData.REPLACED_FOLDER, "profile.json");

        FormerProfilesFolder.CarryOver(_former, _current);

        Read(_current, "account", "Shard", "Hero", "profile.json").Should().Be("mine");
        Read(_current, "account", "Shard", "Hero", RenamedServerData.REPLACED_FOLDER, "profile.json").Should().Be("first start");
        Directory.Exists(staging).Should().BeFalse();
    }

    [Fact]
    public void CarryOver_WaitsUntilThereIsAnAccount()
    {
        Directory.Delete(Path.Combine(_former, "account"), true);

        FormerProfilesFolder.CarryOver(_former, _current).Should().BeFalse();

        File.Exists(Path.Combine(_current, FormerProfilesFolder.MARKER_FILE)).Should().BeFalse();
    }

    [Fact]
    public void CarryOver_LeavesTheSameFolderAlone()
    {
        FormerProfilesFolder.CarryOver(_former, _former + Path.DirectorySeparatorChar).Should().BeFalse();
        File.Exists(Path.Combine(_former, FormerProfilesFolder.MARKER_FILE)).Should().BeFalse();
    }

    /// <summary>The order at a first login after the update: this first, then the server's new name</summary>
    [Fact]
    public void CarryOver_ThenTheRenamedServerFindsThem()
    {
        const string FORMER = "Ultima_ Frost and Ember", CURRENT = "Ultima_ Unforgotten";
        Write("mine", _late, _former, "account", FORMER, "Hero", "profile.json");

        FormerProfilesFolder.CarryOver(_former, _current);
        RenamedServerData.CarryOver(FORMER, CURRENT, _data, _current);

        Read(_current, "account", CURRENT, "Hero", "profile.json").Should().Be("mine");
    }

    private static void Write(string text, DateTime saved, params string[] path)
    {
        string file = Path.Combine(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        File.SetLastWriteTimeUtc(file, saved);
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine(path));
}
