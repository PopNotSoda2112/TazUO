#nullable enable
using System.Collections.Generic;
using ClassicUO.LegionScripting.Steps;

namespace ClassicUO.UnitTests.LegionScripting.Steps;

/// <summary>A world with a few things in it</summary>
internal sealed class FakeStepWorld : IStepWorld
{
    public const uint ME = 1;
    public const uint RAT = 2;
    public const uint PACK = 0x40000001;
    public const uint PICKAXE = 0x40000002;
    public const uint CHEST = 0x40000003;
    public const uint GOLD = 0x40000004;

    public Dictionary<uint, StepThing> Things { get; } = new()
    {
        [ME] = new StepThing { Name = "Jinx", IsPlayer = true, IsCarried = true },
        [RAT] = new StepThing { Name = "a rat" },
        [PACK] = new StepThing { Name = "Backpack", Graphic = 0xE75, IsBackpack = true, IsCarried = true, IsContainer = true },
        [PICKAXE] = new StepThing { Name = "pickaxe", Graphic = 0xE86, Hue = 5, IsCarried = true },
        [CHEST] = new StepThing { Name = "chest", Graphic = 0xE43, IsContainer = true },
        [GOLD] = new StepThing { Name = "gold", Graphic = 0xEED, IsCarried = true, IsStackable = true, Container = PACK }
    };

    public StepSpot Player { get; set; } = new(100, 200, 5);

    public StepThing? Find(uint serial) => Things.GetValueOrDefault(serial);

    public string ButtonText(uint window, int button) => "Smelt";

    public string MenuText(uint serial, int entry) => "Open Bank";
}
