#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ClassicUO.Configuration;
using ClassicUO.LegionScripting;
using ClassicUO.LegionScripting.Steps;
using FluentAssertions;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;
using Xunit;

namespace ClassicUO.UnitTests.LegionScripting.Steps;

public class StepScriptTests
{
    private static readonly StepScriptWords _words = new(step => step.Kind + "\nraise", "No {0} left", "{0} gone", "No way", "Dead", "Unset", number => $"Step {number}");

    public static TheoryData<ScriptStepKind, StepAim> Everything()
    {
        var all = new TheoryData<ScriptStepKind, StepAim>();

        foreach (ScriptStepKind kind in Enum.GetValues<ScriptStepKind>())
            foreach (StepAim aim in Enum.GetValues<StepAim>())
                all.Add(kind, aim);

        return all;
    }

    [Theory]
    [MemberData(nameof(Everything))]
    public void EveryStepRuns(ScriptStepKind kind, StepAim aim)
    {
        ScriptStep step = Step(kind, aim);
        FakeScriptApi api = Run(new ScriptSteps { Steps = [step] });

        api.Calls.Where(call => call.StartsWith("SysMsg")).Should().Equal(kind == ScriptStepKind.Stop ? ["SysMsg(Step 1)"] : []);
    }

    [Theory]
    [InlineData(StepCheck.Health, 50, false, true)]
    [InlineData(StepCheck.Health, 51, false, false)]
    [InlineData(StepCheck.Health, 30, true, true)]
    [InlineData(StepCheck.Mana, 31, true, false)]
    [InlineData(StepCheck.Mana, 50, false, true)]
    [InlineData(StepCheck.Stamina, 50, false, true)]
    [InlineData(StepCheck.Weight, 51, false, false)]
    [InlineData(StepCheck.Weight, 30, true, true)]
    [InlineData(StepCheck.Carrying, 8, false, true)]
    [InlineData(StepCheck.Carrying, 9, false, false)]
    [InlineData(StepCheck.EnemyNear, 5, false, true)]
    [InlineData(StepCheck.EnemyNear, 4, false, false)]
    [InlineData(StepCheck.Journal, 0, false, true)]
    [InlineData(StepCheck.Effect, 0, false, false)]
    [InlineData(StepCheck.Poisoned, 0, false, true)]
    [InlineData(StepCheck.Hidden, 0, false, false)]
    [InlineData(StepCheck.Riding, 0, false, false)]
    public void AnIfRunsOnePart(StepCheck check, int level, bool points, bool met)
    {
        foreach (bool opposite in new[] { false, true })
        {
            var condition = new ScriptStep
            {
                Kind = ScriptStepKind.If, Check = check, Level = level, Graphic = 0xE86, Percent = !points, Below = opposite, Not = opposite, Text = "No ORE (here)."
            };
            var api = new FakeScriptApi { Journal = "There is no ore (here). Try elsewhere" };
            api.Player.IsPoisoned = true;
            Run(new ScriptSteps { Steps = [condition, Words("yes"), new ScriptStep { Kind = ScriptStepKind.Otherwise }, Words("no"), new ScriptStep { Kind = ScriptStepKind.EndIf }, Words("after")] }, api);

            api.Calls.Where(call => call.StartsWith("Msg")).Should().Equal(met != opposite ? "Msg(yes)" : "Msg(no)", "Msg(after)");
        }
    }

    [Fact]
    public void AMessageCountsOnce()
    {
        var api = new FakeScriptApi { Journal = "Your pack is full" };
        Run(new ScriptSteps { Rounds = 3, Steps = [new ScriptStep { Kind = ScriptStepKind.If, Check = StepCheck.Journal, Text = "pack" }, Words("full")] }, api);

        api.Calls.Count(call => call == "Msg(full)").Should().Be(1);
    }

    [Fact]
    public void AStopInsideAnIfEndsTheScript()
    {
        FakeScriptApi api = Run(new ScriptSteps
        {
            Rounds = 0,
            Steps =
            [
                new ScriptStep { Kind = ScriptStepKind.If, Check = StepCheck.Poisoned, Not = true },
                new ScriptStep { Kind = ScriptStepKind.If, Check = StepCheck.Health, Level = 40, Percent = true },
                new ScriptStep { Kind = ScriptStepKind.Stop },
                new ScriptStep { Kind = ScriptStepKind.EndIf },
                new ScriptStep { Kind = ScriptStepKind.EndIf },
                Words("after")
            ]
        });

        api.Calls.Should().Equal("SysMsg(Step 3)");
    }

    [Theory]
    [InlineData(StepRepeat.Times, 3)]
    [InlineData(StepRepeat.While, 0)]
    [InlineData(StepRepeat.Until, 1)]
    public void ALoopRunsUntilItIsDone(StepRepeat repeat, int turns)
    {
        // The enemy is never near
        ScriptStep loop = new() { Kind = ScriptStepKind.Loop, Repeat = repeat, Times = 3, Check = StepCheck.EnemyNear, Level = 10, Not = repeat == StepRepeat.Until };
        FakeScriptApi api = Run(
            new ScriptSteps { Steps = [loop, Words("in"), new ScriptStep { Kind = ScriptStepKind.EndLoop }, Words("after")] },
            new FakeScriptApi { HasEnemy = false }
        );

        api.Calls.Where(call => call.StartsWith("Msg")).Should().Equal([.. Enumerable.Repeat("Msg(in)", turns), "Msg(after)"]);
        api.Calls.Count(call => call == "Pause(0.25)").Should().Be(turns + 1, "every turn gives the game time");
    }

    [Theory]
    [InlineData(StepRepeat.While)]
    [InlineData(StepRepeat.Until)]
    public void ALoopLooksAgainEachTurn(StepRepeat repeat)
    {
        var api = new FakeScriptApi();
        api.Player.Hits = 60;
        api.OnMessage = () => api.Player.Hits -= 10;
        Run(
            new ScriptSteps
            {
                Steps =
                [
                    new ScriptStep { Kind = ScriptStepKind.Loop, Repeat = repeat, Check = StepCheck.Health, Level = 30, Below = repeat == StepRepeat.Until },
                    Words("in")
                ]
            },
            api
        );

        api.Calls.Count(call => call == "Msg(in)").Should().Be(4);
    }

    [Fact]
    public void LeavingEndsTheInnerLoopOnly()
    {
        FakeScriptApi api = Run(new ScriptSteps
        {
            Steps =
            [
                new ScriptStep { Kind = ScriptStepKind.Loop, Times = 2 },
                new ScriptStep { Kind = ScriptStepKind.Loop, Repeat = StepRepeat.While, Check = StepCheck.EnemyNear, Level = 10 },
                Words("in"),
                new ScriptStep { Kind = ScriptStepKind.If, Check = StepCheck.EnemyNear, Level = 10 },
                new ScriptStep { Kind = ScriptStepKind.LeaveLoop },
                new ScriptStep { Kind = ScriptStepKind.EndIf },
                Words("never"),
                new ScriptStep { Kind = ScriptStepKind.EndLoop },
                Words("out"),
                new ScriptStep { Kind = ScriptStepKind.EndLoop },
                Words("after")
            ]
        });

        api.Calls.Where(call => call.StartsWith("Msg")).Should().Equal("Msg(in)", "Msg(out)", "Msg(in)", "Msg(out)", "Msg(after)");
    }

    [Theory]
    [InlineData(StepCheck.Journal)]
    [InlineData(StepCheck.Effect)]
    [InlineData(StepCheck.Carrying)]
    public void ABlankConditionStopsTheScript(StepCheck check)
    {
        ScriptStep loop = new() { Kind = ScriptStepKind.Loop, Repeat = StepRepeat.Until, Check = check, Level = 10, Text = " " };

        Run(new ScriptSteps { Steps = [loop, Words("in")] }).Calls.Should().Equal("Msg(in)", "Pause(0.25)", "SysMsg(Unset)");
    }

    [Fact]
    public void DyingBeforeLeavingALoopEndsTheScript()
    {
        var api = new FakeScriptApi();
        api.OnMessage = () => api.Player.IsDead = true;
        Run(
            new ScriptSteps
            {
                Steps =
                [
                    new ScriptStep { Kind = ScriptStepKind.Loop, Times = 5 }, Words("in"), new ScriptStep { Kind = ScriptStepKind.LeaveLoop },
                    new ScriptStep { Kind = ScriptStepKind.EndLoop }, Words("after")
                ]
            },
            api
        );

        api.Calls.Should().Equal("Msg(in)", "Pause(0.25)", "SysMsg(Dead)");
    }

    [Fact]
    public void DyingEndsALoop()
    {
        var api = new FakeScriptApi();
        api.OnMessage = () => api.Player.IsDead = true;
        Run(new ScriptSteps { Steps = [new ScriptStep { Kind = ScriptStepKind.Loop, Times = 5 }, Words("in")] }, api);

        api.Calls.Should().Equal("Msg(in)", "Pause(0.25)", "SysMsg(Dead)");
    }

    private static ScriptStep Words(string words) => new() { Kind = ScriptStepKind.Say, Voice = "say", Text = words };

    [Fact]
    public void EveryCommandExists()
    {
        IEnumerable<string> used = Enum.GetValues<ScriptStepKind>()
            .SelectMany(kind => Enum.GetValues<StepAim>().Select(aim => Step(kind, aim)))
            .Concat(StepScriptWriter.Voices.Keys.Select(voice => new ScriptStep { Kind = ScriptStepKind.Say, Voice = voice }))
            .SelectMany(step => Regex.Matches(StepScriptWriter.Write(new ScriptSteps { Steps = [step] }, _words), @"\bAPI\.(\w+)"))
            .Select(match => match.Groups[1].Value)
            .Distinct();
        HashSet<string> known = [.. typeof(LegionAPI).GetMembers(BindingFlags.Public | BindingFlags.Instance).Select(member => member.Name)];
        known.UnionWith(typeof(LegionAPI).GetNestedTypes().Select(type => type.Name));

        used.Should().BeSubsetOf(known);
    }

    [Fact]
    public void MiningRunsInOrder()
    {
        FakeScriptApi api = Run(new ScriptSteps
        {
            Rounds = 2,
            Steps =
            [
                new ScriptStep { Kind = ScriptStepKind.Use, Aim = StepAim.AnyOfKind, Graphic = 0xE86, Hue = 5, Name = "pickaxe" },
                new ScriptStep { Kind = ScriptStepKind.TargetSpot, Aim = StepAim.SameDirection, Offset = new StepSpot(0, -1, 0), Seconds = 5 },
                new ScriptStep { Kind = ScriptStepKind.Wait, Seconds = 1.5 }
            ]
        });

        string[] round =
        [
            $"FindType(3718, {FakeStepWorld.PACK}, 5)", $"UseObject({FakeStepWorld.PICKAXE}, False)", "TargetLandRel(0, -1)", "Pause(1.5)", "Pause(0.25)"
        ];
        api.Calls.Should().Equal([.. round, .. round]);
    }

    [Fact]
    public void EndlessScriptGoesOnUntilStopped() =>
        Run(new ScriptSteps { Rounds = 0, Steps = [new ScriptStep { Kind = ScriptStepKind.Say, Voice = "say", Text = "hi" }] })
            .Calls.Count(call => call == "Msg(hi)").Should().Be(3);

    [Fact]
    public void StopsWhenTheItemsRunOut()
    {
        var api = new FakeScriptApi { HasItems = false };
        Run(
            new ScriptSteps
            {
                Rounds = 0,
                Steps = [Step(ScriptStepKind.Use, StepAim.AnyOfKind), new ScriptStep { Kind = ScriptStepKind.Say, Text = "still going" }]
            },
            api
        );

        api.Calls[^1].Should().Be("SysMsg(No pick{0} \"axe\" left)");
        api.Calls.Should().NotContain(call => call.StartsWith("Msg"));
    }

    [Fact]
    public void WindowAnswersArriveWhole() =>
        Run(new ScriptSteps { Steps = [Step(ScriptStepKind.WindowButton, StepAim.ThisOne)] })
            .Calls.Should().Contain("ReplyGump(3, 4026531841, -1+7, 4=a\"b\\c\né)");

    [Fact]
    public void StepsComeBackFromTheirFile()
    {
        ScriptSteps steps = Everyone();
        string code = StepScriptWriter.Write(steps, _words);
        string file = StepScriptFile.Join(code, steps);

        StepScriptFile.HasSteps(file.Split('\n')).Should().BeTrue();
        StepScriptFile.Read(file)!.Should().BeEquivalentTo(steps);
        StepScriptFile.Read(file.Replace("\n", "\r\n")).Should().NotBeNull("other editors change line ends");
        StepScriptFile.Read(file.Replace("API.Dismount", "API.Mount")).Should().BeNull("the code was changed by hand");
        StepScriptFile.Read(code).Should().BeNull();
        StepScriptFile.Read(file[..^40]).Should().BeNull("half a file is no script");
        Execute(file, new FakeScriptApi());
    }

    [Fact]
    public void EveryDescriptionHasItsText()
    {
        Dictionary<string, string> texts = LangIniSerializer.ReadEmbedded();

        // Without a language loaded, a text without parts is its key; one with parts is empty
        foreach (ScriptStepKind kind in Enum.GetValues<ScriptStepKind>())
            foreach (StepAim aim in Enum.GetValues<StepAim>())
                StepDescriber.Describe(Step(kind, aim)).Should().NotBe(kind.ToString());

        foreach (string voice in StepScriptWriter.Voices.Keys)
            texts.Should().ContainKey("scriptsteps_do_say_" + voice);

        foreach (StepCheck check in Enum.GetValues<StepCheck>())
        {
            string name = check.ToString().ToLowerInvariant();
            texts.Should().ContainKey("scriptsteps_check_" + name);
            texts.Should().ContainKey($"scriptsteps_do_when_{name}{(StepConditions.Compares(check) ? "_below" : string.Empty)}");
            texts.Should().ContainKey($"scriptsteps_do_when_{name}{(StepConditions.Compares(check) ? "_from" : "_not")}");
        }
    }

    private static ScriptSteps Everyone() => new()
    {
        Rounds = 4,
        Steps = [.. Enum.GetValues<ScriptStepKind>().Select(kind => Step(kind, StepAim.AnyOfKind))]
    };

    private static ScriptStep Step(ScriptStepKind kind, StepAim aim) => new()
    {
        Kind = kind,
        Aim = aim,
        Serial = FakeStepWorld.PICKAXE,
        Graphic = 0xE86,
        Hue = 5,
        Name = "pick{0} \"axe\"",
        Text = kind == ScriptStepKind.Say ? "line\n\"two\" \\ é \u2028" : "primary",
        Voice = "partymsg",
        Seconds = 0.1,
        Button = 3,
        Window = 0xF0000001,
        Switches = [uint.MaxValue, 7],
        Entries = [new StepEntry(4, "a\"b\\c\né")],
        Destination = FakeStepWorld.CHEST,
        Spot = new StepSpot(3000, 2000, -15),
        Offset = new StepSpot(-1, 2, 0),
        Path = [new StepSpot(4, 4, 0), new StepSpot(10, 10, 0)]
    };

    private static FakeScriptApi Run(ScriptSteps steps, FakeScriptApi? api = null)
    {
        api ??= new FakeScriptApi();
        Execute(StepScriptWriter.Write(steps, _words), api);

        return api;
    }

    private static void Execute(string code, FakeScriptApi api)
    {
        ScriptEngine engine = Python.CreateEngine();
        ScriptScope scope = engine.CreateScope();
        engine.GetBuiltinModule().SetVariable("API", api);
        engine.Execute(code.Replace("import API\n", "\n"), scope);
    }
}
