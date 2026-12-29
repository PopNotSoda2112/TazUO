#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game.Managers;

/// <summary>Which open containers loot an item with one click</summary>
public class SingleClickLootTests
{
    private const uint MOBILE = 0x00000001;

    // Every world hears the shared tooltip event, so these stay clear of the serials other tests use
    private const uint FIRST = 0x40C11C00;
    private const ushort CORPSE = 0x2006;
    private const ushort BAG = 0x0E76;
    private const ushort VASE = 0x0B46;
    private const ushort STATUE = 0x1947;

    private readonly World _world = new();

    public SingleClickLootTests() => Client.UnitTestingActive = true;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EachOption_CoversItsOwnContainersAndTheBagsInThem(bool corpses, bool containers)
    {
        var profile = new Profile { CorpseSingleClickLoot = corpses, ContainerSingleClickLoot = containers };
        Item corpse = Add(FIRST + 1, CORPSE);
        Item chest = Add(FIRST + 2, BAG);

        SingleClickLoot.IsOnFor(profile, _world, corpse).Should().Be(corpses);
        SingleClickLoot.IsOnFor(profile, _world, Add(FIRST + 3, BAG, corpse.Serial)).Should().Be(corpses);
        SingleClickLoot.IsOnFor(profile, _world, chest).Should().Be(containers);
        SingleClickLoot.IsOnFor(profile, _world, Add(FIRST + 4, BAG, chest.Serial)).Should().Be(containers);
    }

    [Fact]
    public void WhatAMobileCarries_IsLeftOut()
    {
        var profile = new Profile { CorpseSingleClickLoot = true, ContainerSingleClickLoot = true };
        Item backpack = Add(FIRST + 1, BAG, MOBILE);

        SingleClickLoot.IsOnFor(profile, _world, backpack).Should().BeFalse();
        SingleClickLoot.IsOnFor(profile, _world, Add(FIRST + 2, BAG, backpack.Serial)).Should().BeFalse();
        SingleClickLoot.IsOnFor(profile, _world, null).Should().BeFalse();
    }

    [Theory]
    [InlineData("backpack", true, SingleClickLootKinds.Bags, (int)ClilocValues.ContentsWithWeightLimit)]
    [InlineData("bag", true, SingleClickLootKinds.Bags, (int)ClilocValues.Contents)]
    [InlineData("bookcase", true, SingleClickLootKinds.Bags, (int)ClilocValues.ContentsCount)]
    [InlineData("quiver", true, SingleClickLootKinds.Quivers, (int)ClilocValues.QuiverArrows, (int)ClilocValues.ContentsWithWeightLimit)]
    [InlineData("bard song book", true, SingleClickLootKinds.Books, 1061182)]
    [InlineData("Ancient Tome", false, SingleClickLootKinds.Books)]
    [InlineData("sword", false, SingleClickLootKinds.Unidentified, 1042971, 1029774)]
    [InlineData("quiver", true, SingleClickLootKinds.Unidentified, (int)ClilocValues.AppraiseFirst)]
    [InlineData("metal box", true, SingleClickLootKinds.ClosedContainers)]
    [InlineData("sword", false, SingleClickLootKinds.None, 1061182)]
    public void GetKind_GoesByTheTooltipThenTheTile(string tile, bool container, SingleClickLootKinds kind, params int[] clilocs) =>
        SingleClickLoot.GetKind(clilocs, tile, container).Should().Be(kind);

    [Fact]
    public void ByDefault_OnlyBagsAreLeftOut() =>
        (~new Profile().SingleClickLootKinds & (SingleClickLootKinds)0b11111).Should().Be(SingleClickLootKinds.Bags);

    [Theory]
    [InlineData(CORPSE)]
    [InlineData(BAG)]
    public void DoubleClick_LootsFromCorpsesAndChestsAndTheBagsInThem(ushort root)
    {
        var profile = new Profile { DoubleClickToLootInsideContainers = true };
        Item container = Add(FIRST + 1, root);
        Item bag = Add(FIRST + 2, BAG, container.Serial);
        Item vase = Add(FIRST + 3, VASE, container.Serial);

        SingleClickLoot.IsDoubleClickLoot(profile, _world, vase, "vase", false, []).Should().BeTrue();
        SingleClickLoot.IsDoubleClickLoot(profile, _world, Add(FIRST + 4, VASE, bag.Serial), "vase", false, []).Should().BeTrue();
        SingleClickLoot.IsDoubleClickLoot(new Profile { DoubleClickToLootInsideContainers = false }, _world, vase, "vase", false, []).Should().BeFalse();
    }

    [Fact]
    public void DoubleClick_StillUsesWhatAMobileCarries()
    {
        var profile = new Profile { DoubleClickToLootInsideContainers = true };
        Item backpack = Add(FIRST + 1, BAG, MOBILE);
        Item bag = Add(FIRST + 2, BAG, backpack.Serial);

        SingleClickLoot.IsDoubleClickLoot(profile, _world, Add(FIRST + 3, VASE, backpack.Serial), "vase", false, []).Should().BeFalse();
        SingleClickLoot.IsDoubleClickLoot(profile, _world, Add(FIRST + 4, VASE, bag.Serial), "vase", false, []).Should().BeFalse();
    }

    [Theory]
    [InlineData("statue", true, (int)ClilocValues.AppraiseFirst)]
    [InlineData("wooden box", true, (int)ClilocValues.AppraiseFirst)]
    [InlineData("statue", true, 1072789)]
    [InlineData("barrel", true, 1072789)]
    [InlineData("Keg", true, 1072789)]
    [InlineData("crystal ball", true, 1072789)]
    [InlineData("barrel", false, 1072789, (int)ClilocValues.ContentsWithWeightLimit)]
    [InlineData("barrel", false)]
    [InlineData("bag", false, 1072789)]
    [InlineData("apple barrel", false, 1072789)]
    [InlineData("book", false, 1072789)]
    public void DoubleClick_OpensContainersButLootsAntiquesWithTheirArt(string tile, bool loots, params int[] clilocs)
    {
        var profile = new Profile { DoubleClickToLootInsideContainers = true };
        Item chest = Add(FIRST + 1, BAG);
        Item item = Add(FIRST + 2, STATUE, chest.Serial);

        SingleClickLoot.IsDoubleClickLoot(profile, _world, item, tile, true, clilocs).Should().Be(loots);
    }

    private Item Add(uint serial, ushort graphic, uint container = 0xFFFF_FFFF)
    {
        Item item = _world.GetOrCreateItem(serial);
        item.Graphic = graphic;
        item.Container = container;

        return item;
    }
}
