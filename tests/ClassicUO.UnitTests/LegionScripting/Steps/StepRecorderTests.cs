#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.LegionScripting;
using ClassicUO.LegionScripting.Steps;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.LegionScripting.Steps;

public class StepRecorderTests
{
    private readonly FakeStepWorld _world = new();
    private readonly List<ScriptStep> _steps = [];
    private readonly StepRecorder _recorder;
    private int _position;

    public StepRecorderTests() => _recorder = new StepRecorder(_world);

    [Fact]
    public void ToolInPackBecomesAnyOfItsKind()
    {
        Record("useitem", 0, ("serial", FakeStepWorld.PICKAXE));

        _steps.Single().Should().BeEquivalentTo(new { Kind = ScriptStepKind.Use, Aim = StepAim.AnyOfKind, Graphic = 0xE86, Hue = 5, Name = "pickaxe" });
    }

    [Theory]
    [InlineData(FakeStepWorld.CHEST, StepAim.ThisOne)]
    [InlineData(FakeStepWorld.PACK, StepAim.ThisOne)]
    [InlineData(FakeStepWorld.RAT, StepAim.ThisOne)]
    [InlineData(FakeStepWorld.ME, StepAim.Self)]
    public void OthersStayThemselves(uint serial, StepAim aim)
    {
        Record("target", 0, ("serial", serial));

        _steps.Single().Aim.Should().Be(aim);
    }

    [Fact]
    public void PausesBecomeStepsAndTargetsWaitByThemselves()
    {
        Record("useitem", 9000, ("serial", FakeStepWorld.PICKAXE));
        Record("targetlocation", 4000, ("x", (ushort)101), ("y", (ushort)198), ("z", (short)5), ("graphic", (ushort)0x53B));
        Record("useitem", 1500, ("serial", FakeStepWorld.PICKAXE));
        Record("useitem", 200, ("serial", FakeStepWorld.CHEST));

        _steps.Select(step => step.Kind).Should().Equal(
            ScriptStepKind.Use, ScriptStepKind.TargetSpot, ScriptStepKind.Wait, ScriptStepKind.Use, ScriptStepKind.Use);
        _steps[1].Seconds.Should().Be(7);
        _steps[1].Offset.Should().Be(new StepSpot(1, -2, 0));
        _steps[2].Seconds.Should().Be(1.5);
    }

    [Fact]
    public void IgnoredActionsStillCountAsTime()
    {
        Record("useitem", 0, ("serial", FakeStepWorld.CHEST));
        Record("waitforgump", 700, ("id", 5u));
        Record("useitem", 700, ("serial", FakeStepWorld.PICKAXE));

        _steps[1].Seconds.Should().Be(1.4);
    }

    [Fact]
    public void OneCastHeardTwiceIsOneStep()
    {
        Record("cast", 0, ("spell", "Heal"));
        Record("cast", 1, ("spell", "Heal"));
        Record("cast", 2000, ("spell", "Heal"));

        _steps.Count(step => step.Kind == ScriptStepKind.Cast).Should().Be(2);
    }

    [Fact]
    public void WalkIsOneStepAndEndsAtATeleporter()
    {
        for (int i = 1; i <= 20; i++)
        {
            _world.Player = new StepSpot(100 + i, 200, 0);
            Record("run", 200);
        }

        Record(ScriptRecorder.ACTION_JUMP, 200);
        _world.Player = new StepSpot(501, 500, 0);
        Record("walk", 200);

        _steps.Should().HaveCount(2);
        _steps[0].Tiles.Should().Be(20);
        _steps[0].EndsElsewhere.Should().BeTrue();
        _steps[0].Path.Should().EndWith(new StepSpot(120, 200, 0));
        _steps[0].Path.Should().HaveCount(3);
        _steps[1].EndsElsewhere.Should().BeFalse();
    }

    [Fact]
    public void DropsKnowTheirPlace()
    {
        Record("dragdrop", 0, ("from", FakeStepWorld.GOLD), ("to", FakeStepWorld.PACK), ("amount", 50));
        Record("dragdrop", 0, ("from", FakeStepWorld.GOLD), ("to", FakeStepWorld.CHEST));
        Record("dragdrop", 0, ("from", FakeStepWorld.GOLD), ("to", uint.MaxValue), ("x", 101), ("y", 201));
        Record("dragdrop", 0, ("from", FakeStepWorld.CHEST), ("to", FakeStepWorld.GOLD));

        _steps[0].Should().BeEquivalentTo(new { ToBackpack = true, Amount = 50, Aim = StepAim.AnyOfKind });
        _steps[1].Should().BeEquivalentTo(new { ToBackpack = false, Amount = 0, DestinationName = "chest" });
        _steps[2].Should().BeEquivalentTo(new { Destination = 0u, Offset = new StepSpot(1, 1, 0) });
        _steps[3].ToBackpack.Should().BeTrue("a pile in the pack may be gone next time");
    }

    [Fact]
    public void QueuedActionsHeardTwiceAreOneStep()
    {
        Record("dragdrop", 0, ("from", FakeStepWorld.GOLD), ("to", FakeStepWorld.CHEST), ("amount", 50));
        Record("dragdrop", 900, ("from", FakeStepWorld.GOLD), ("to", FakeStepWorld.CHEST));
        Record("mount", 100, ("serial", FakeStepWorld.RAT));
        Record("useitem", 100, ("serial", FakeStepWorld.RAT));

        _steps.Where(step => step.Kind != ScriptStepKind.Wait).Select(step => step.Kind).Should().Equal(ScriptStepKind.Move, ScriptStepKind.Mount);
        _steps[0].Amount.Should().Be(50);
    }

    [Fact]
    public void WindowAnswersKeepTheirTextWhole()
    {
        ScriptRecorder recorder = ScriptRecorder.Instance;
        RecordedAction? heard = null;
        void Hear(object? sender, RecordedAction action) => heard = action;
        recorder.ActionRecorded += Hear;
        recorder.StartRecording();

        try
        {
            recorder.RecordReplyGump(0xF0000001, 3, [0xFFFFFFFF], [Tuple.Create((ushort)4, "a;5:b")]);
        }
        finally
        {
            recorder.StopRecording();
            recorder.ActionRecorded -= Hear;
        }

        _recorder.Record(heard!, _steps, 0);

        ScriptStep step = _steps.Single();
        step.Should().BeEquivalentTo(new { Window = 0xF0000001, Button = 3, Name = "Smelt" });
        step.Switches.Should().Equal(0xFFFFFFFF);
        step.Entries.Should().Equal(new StepEntry(4, "a;5:b"));
    }

    private void Record(string type, uint delay, params (string Key, object Value)[] parameters) =>
        _position = _recorder.Record(new RecordedAction(type, parameters.ToDictionary(p => p.Key, p => p.Value), 0, delay), _steps, _position);
}
