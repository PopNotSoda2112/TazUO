#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClassicUO.UnitTests.LegionScripting.Steps;

/// <summary>Takes the script commands with the parameter types of the real ones, and lists the calls</summary>
public sealed class FakeScriptApi
{
    public List<string> Calls { get; } = [];
    public bool HasItems { get; set; } = true;
    public bool HasEnemy { get; set; } = true;

    /// <summary>How many rounds an endless script gets</summary>
    public int RoundsLeft { get; set; } = 3;

    public bool StopRequested => RoundsLeft-- <= 0;
    public uint Backpack => FakeStepWorld.PACK;
    public uint LastTargetSerial => 77;
    public FakeThing Player { get; } = new(FakeStepWorld.ME);
    public FakeNotoriety Notoriety { get; } = new();

    public void Pause(double seconds) => Add("Pause", seconds);
    public void SysMsg(string message, ushort hue = 946) => Add("SysMsg", message);
    public bool IsProcessingUseItemQueue() => false;
    public void UseObject(uint serial, bool skipQueue = true) => Add("UseObject", serial, skipQueue);
    public void EquipItem(uint serial, bool kr = false) => Add("EquipItem", serial);
    public FakeThing? FindItem(uint serial) => HasItems ? new FakeThing(serial) : null;
    public FakeThing? FindMobile(uint serial) => null;
    public bool WaitForTarget(string targetType = "any", double timeout = 5) => true;
    public bool HasTarget(string targetType = "any") => false;
    public void CancelTarget() => Add("CancelTarget");
    public void Target(uint serial) => Add("Target", serial);
    public void Target(ushort x, ushort y, short z, ushort graphic = ushort.MaxValue) => Add("Target", x, y, z, graphic);
    public void TargetLandRel(int xOffset, int yOffset) => Add("TargetLandRel", xOffset, yOffset);
    public void TargetTileRel(int xOffset, int yOffset, ushort graphic = ushort.MaxValue, bool tilesOnly = true) => Add("TargetTileRel", xOffset, yOffset);
    public void CastSpell(string spellName) => Add("CastSpell", spellName);
    public void UseSkill(string skillName) => Add("UseSkill", skillName);
    /// <summary>Runs whenever the script speaks</summary>
    public System.Action? OnMessage { get; set; }

    public void Msg(string message, ushort hue = 0)
    {
        Add("Msg", message);
        OnMessage?.Invoke();
    }
    public void PartyMsg(string message) => Add("PartyMsg", message);
    public void Attack(uint serial) => Add("Attack", serial);
    public bool BandageSelf() => true;
    public void ToggleAbility(string ability) => Add("ToggleAbility", ability);
    public void Virtue(string virtue) => Add("Virtue", virtue);
    public void Mount(uint serial = uint.MaxValue, bool skipQueue = true) => Add("Mount", serial);
    public void Dismount(bool skipQueue = true) => Add("Dismount");
    public bool WaitForGump(uint ID = uint.MaxValue, double delay = 5) => true;
    public void ContextMenu(uint serial, ushort entry) => Add("ContextMenu", serial, entry);
    public bool MenuResponseCurrent(int index, ushort itemGraphic = 0, ushort itemHue = 0) => true;
    public bool GrayMenuResponseCurrent(ushort index) => true;

    public FakeThing? FindType(uint graphic, uint container = uint.MaxValue, ushort range = ushort.MaxValue, ushort hue = ushort.MaxValue, ushort minamount = 0)
    {
        Add("FindType", graphic, container, hue);

        return HasItems ? new FakeThing(FakeStepWorld.PICKAXE) : null;
    }

    /// <summary>The journal, one message a line</summary>
    public string Journal { get; set; } = string.Empty;

    public FakeThing[] FindTypeAll(uint graphic, uint container = uint.MaxValue, ushort range = ushort.MaxValue, ushort hue = ushort.MaxValue, ushort minamount = 0) =>
        HasItems && container == Backpack ? [new FakeThing(1), new FakeThing(2)] : [];

    public bool InJournal(string msg, bool clearMatches = false) => Regex.IsMatch(Journal, msg[1..]);
    public void ClearJournal(string matchingEntries = "") => Journal = Regex.Replace(Journal, matchingEntries[1..], string.Empty);
    public bool BuffExists(string buffName) => buffName == "Bless";

    public FakeThing? NearestMobile(IList notoriety, int maxDistance = 10) => HasEnemy && maxDistance >= 5 ? new FakeThing(FakeStepWorld.RAT) : null;

    public void QueueMoveItem(uint serial, uint destination, ushort amt = 0, int x = 0xFFFF, int y = 0xFFFF) => Add("QueueMoveItem", serial, destination, amt);

    public void QueueMoveItemOffset(uint serial, ushort amt = 0, int x = 0, int y = 0, int z = int.MinValue, bool OSI = false) =>
        Add("QueueMoveItemOffset", serial, amt, x, y);

    public bool ContextMenu(uint serial, string entry, double timeout = 5)
    {
        Add("ContextMenu", serial, entry);

        return true;
    }

    public bool ReplyGump(int button, uint gump = uint.MaxValue, IEnumerable<int>? switches = null, IEnumerable<object>? entries = null)
    {
        Add("ReplyGump", button, gump, string.Join("+", switches ?? []), string.Join("+", entries!.Cast<IList>().Select(entry => $"{entry[0]}={entry[1]}")));

        return true;
    }

    public bool Pathfind(int x, int y, int z = int.MinValue, int distance = 1, bool wait = false, int timeout = 10, bool run = true)
    {
        Add("Pathfind", x, y, z, distance);

        return true;
    }

    private void Add(string name, params object[] values) =>
        Calls.Add($"{name}({string.Join(", ", values.Select(value => System.Convert.ToString(value, CultureInfo.InvariantCulture)))})");
}

public sealed class FakeThing(uint serial)
{
    public uint Serial { get; } = serial;
    public int X { get; } = 10;
    public int Y { get; } = 10;
    public bool IsDead { get; set; }
    public int Amount { get; set; } = 4;
    public int Hits { get; set; } = 30;
    public int HitsMax { get; set; } = 60;
    public int Mana { get; set; } = 30;
    public int ManaMax { get; set; } = 60;
    public int Stamina { get; set; } = 30;
    public int StaminaMax { get; set; } = 60;
    public ushort Weight { get; set; } = 30;
    public ushort WeightMax { get; set; } = 60;
    public bool IsPoisoned { get; set; }
    public bool IsHidden { get; set; }
    public bool IsMounted { get; set; }
}

public sealed class FakeNotoriety
{
    public int Gray => 3;
    public int Criminal => 4;
    public int Enemy => 5;
    public int Murderer => 6;
}
