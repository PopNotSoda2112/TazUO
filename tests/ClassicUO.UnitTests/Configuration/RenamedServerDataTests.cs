#nullable enable
using System;
using System.IO;
using ClassicUO.Configuration;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Configuration;

/// <summary>Settings saved under a server's former name follow it to the new one, once, and the originals stay</summary>
public class RenamedServerDataTests : IDisposable
{
    private const string FORMER = "Ultima: Frost and Ember";
    private const string CURRENT = "Ultima: Unforgotten";

    private readonly string _data = Path.Combine(Path.GetTempPath(), "RenamedServerDataTests-" + Guid.NewGuid().ToString("N"));
    private readonly string _formerCharacter;
    private readonly string _currentCharacter;

    public RenamedServerDataTests()
    {
        _formerCharacter = Path.Combine(_data, "Profiles", "account", Folder(FORMER), "Hero");
        _currentCharacter = Path.Combine(_data, "Profiles", "account", Folder(CURRENT), "Hero");
        Write(Path.Combine(_formerCharacter, "profile.json"), "old");
        Write(Path.Combine(_formerCharacter, "backups", "profile.json.1"), "backup");
        Write(Path.Combine(_data, Folder(FORMER), "account", "account.json"), "old account");
    }

    public void Dispose() => Directory.Delete(_data, true);

    [Fact]
    public void FormerName_KnowsOnlyTheRenamedServer()
    {
        RenamedServerData.FormerName(CURRENT).Should().Be(FORMER);
        RenamedServerData.FormerName(FORMER).Should().BeNull();
        RenamedServerData.FormerName("Another shard").Should().BeNull();
        RenamedServerData.FormerName(null).Should().BeNull();
    }

    [Fact]
    public void CarryOver_CopiesEveryFolderAndKeepsTheOriginals()
    {
        CarryOver().Should().BeTrue();

        Read(_currentCharacter, "profile.json").Should().Be("old");
        Read(_currentCharacter, "backups", "profile.json.1").Should().Be("backup");
        Read(_data, Folder(CURRENT), "account", "account.json").Should().Be("old account");
        Read(_formerCharacter, "profile.json").Should().Be("old");
        Directory.GetDirectories(Path.GetDirectoryName(_currentCharacter)!).Should().ContainSingle();
    }

    [Fact]
    public void CarryOver_NeverReplacesChangesMadeAfterIt()
    {
        CarryOver();
        Write(Path.Combine(_currentCharacter, "profile.json"), "new");

        CarryOver().Should().BeFalse();

        Read(_currentCharacter, "profile.json").Should().Be("new");
    }

    [Fact]
    public void CarryOver_SetsAsideTheDefaultsAnOlderClientMadeAfterTheRename()
    {
        Write(Path.Combine(_currentCharacter, "profile.json"), "defaults");

        CarryOver();

        Read(_currentCharacter, "profile.json").Should().Be("old");
        Read(_currentCharacter, RenamedServerData.REPLACED_FOLDER, "profile.json").Should().Be("defaults");
    }

    [Fact]
    public void CarryOver_RestartsACopyThatWasCutShort()
    {
        Write(Path.Combine(_currentCharacter + ".carrying-over", "profile.json"), "ol");

        CarryOver();

        Read(_currentCharacter, "profile.json").Should().Be("old");
        Directory.Exists(_currentCharacter + ".carrying-over").Should().BeFalse();
    }

    [Fact]
    public void CarryOver_FinishesACopyThatOnlyMissedItsLastStep()
    {
        string staging = _currentCharacter + ".carrying-over";
        Write(Path.Combine(staging, "profile.json"), "old");
        Write(Path.Combine(staging, RenamedServerData.MARKER_FILE), "");
        Write(Path.Combine(staging, RenamedServerData.REPLACED_FOLDER, "profile.json"), "defaults");

        Write(Path.Combine(_currentCharacter, "profile.json"), "defaults again");

        CarryOver();

        Read(_currentCharacter, "profile.json").Should().Be("old");
        Read(_currentCharacter, RenamedServerData.REPLACED_FOLDER, "profile.json").Should().Be("defaults");
        Read(_currentCharacter, RenamedServerData.REPLACED_FOLDER + "-2", "profile.json").Should().Be("defaults again");
    }

    [Fact]
    public void CarryOver_LeavesNewCharactersAndNewPlayersAlone()
    {
        string newcomer = Path.Combine(Path.GetDirectoryName(_currentCharacter)!, "Newcomer");
        Write(Path.Combine(newcomer, "profile.json"), "mine");

        CarryOver();

        Read(newcomer, "profile.json").Should().Be("mine");
        RenamedServerData.CarryOver(FORMER, CURRENT, Path.Combine(_data, "empty"), Path.Combine(_data, "none")).Should().BeFalse();
    }

    private bool CarryOver() => RenamedServerData.CarryOver(FORMER, CURRENT, _data, Path.Combine(_data, "Profiles"));

    private static string Folder(string server) => ClassicUO.Utility.FileSystemHelper.RemoveInvalidChars(server);

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(parts));

    private static void Write(string file, string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }
}
