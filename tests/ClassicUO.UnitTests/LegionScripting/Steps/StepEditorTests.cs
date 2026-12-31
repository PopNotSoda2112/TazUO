#nullable enable
using System.Linq;
using ClassicUO.LegionScripting.Steps;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.LegionScripting.Steps;

public class StepEditorTests
{
    private readonly StepEditor _editor;
    private int _saves;

    public StepEditorTests()
    {
        _editor = new StepEditor(new FakeStepWorld(), _ =>
        {
            _saves++;

            return true;
        });
        _editor.Open(new ScriptSteps());
        Add("a");
        Add("b");
        Add("c");
    }

    [Fact]
    public void StepsGoBelowTheChosenOne()
    {
        _editor.Choose(0);
        Add("x");

        Order().Should().Be("axbc");
        _editor.Chosen.Should().Be(1);
    }

    [Fact]
    public void MovesCopiesAndRemoves()
    {
        _editor.Move(true);
        Order().Should().Be("abc", "the last one can't go further");
        _editor.Move(false);
        Order().Should().Be("acb");
        _editor.Repeat();
        Order().Should().Be("accb");
        _editor.Script.Steps[1].Should().NotBeSameAs(_editor.Script.Steps[2]);
        _editor.Remove();
        _editor.Remove();
        Order().Should().Be("ac");
        _editor.Remove();
        _editor.Remove();
        _editor.Remove();
        _editor.Chosen.Should().Be(-1);
    }

    [Fact]
    public void UndoTakesBackTypingAtOnce()
    {
        var box = new object();
        ScriptStep step = _editor.Step!;
        _editor.Do(() => step.Text = "cd", box);
        _editor.Do(() => step.Text = "cde", box);
        _editor.Undo();

        Order().Should().Be("abc");
        _editor.Undo();
        Order().Should().Be("ab");
        _saves.Should().BeGreaterThan(5);
    }

    [Fact]
    public void AnIfKeepsItsPartsTogether()
    {
        _editor.Choose(0);
        AddIf();
        Order().Should().Be("a[]bc");
        Add("x");
        _editor.Choose(1);
        _editor.AddOtherwise();
        _editor.Choose(1);
        _editor.AddOtherwise();
        Order().Should().Be("a[x|]bc", "one otherwise is enough");
        _editor.Move(true);
        Order().Should().Be("ab[x|]c");
        _editor.Repeat();
        Order().Should().Be("ab[x|][x|]c");
        _editor.Chosen.Should().Be(6);
        _editor.Move(false);
        Order().Should().Be("ab[x|[x|]]c", "it goes inside the one above");
        _editor.Remove();
        Order().Should().Be("ab[x|x]c", "the steps inside stay");
        _editor.Undo();
        Order().Should().Be("ab[x|[x|]]c");
    }

    [Fact]
    public void MarkersStayInsideTheirIf()
    {
        AddIf();
        Add("x");
        AddIf();
        _editor.Choose(3);
        _editor.AddOtherwise();
        Order().Should().Be("abc[x[]|]");
        _editor.Move(true);
        Order().Should().Be("abc[x[]|]");
        _editor.Move(false);
        Order().Should().Be("abc[x|[]]", "it passes the inner if whole");
        _editor.Move(false);
        _editor.Move(false);
        Order().Should().Be("abc[|x[]]");
        _editor.Choose(8);
        _editor.Move(true);
        _editor.Move(false);
        Order().Should().Be("abc[|x][]");
        _editor.Remove();
        Order().Should().Be("abcx[]", "removing the end removes the if");
    }

    [Fact]
    public void AnyOrderOfChangesLeavesWholeIfs()
    {
        var random = new System.Random(7);

        for (int i = 0; i < 3000; i++)
        {
            _editor.Choose(random.Next(_editor.Script.Steps.Count));

            switch (random.Next(_editor.Script.Steps.Count > 40 ? 5 : 9))
            {
                case 0 or 1: _editor.Remove(); break;
                case 2: _editor.Move(true); break;
                case 3: _editor.Move(false); break;
                case 4: _editor.Undo(); break;
                case 5: AddIf(); break;
                case 6: _editor.AddOtherwise(); break;
                case 7: _editor.Add(Marker(ScriptStepKind.Loop)); break;
                default: _editor.Repeat(); break;
            }

            StepBlocks.Repair(_editor.Script.Steps).Should().Equal(_editor.Script.Steps);
        }
    }

    [Fact]
    public void BrokenIfsAreRepaired()
    {
        ScriptStep[] broken =
        [
            Marker(ScriptStepKind.EndIf), Marker(ScriptStepKind.Otherwise), Marker(ScriptStepKind.If), Marker(ScriptStepKind.Otherwise),
            Marker(ScriptStepKind.Otherwise), Marker(ScriptStepKind.If)
        ];
        _editor.Open(new ScriptSteps { Steps = [.. broken] });

        Order().Should().Be("[|[]]");

        _editor.Open(new ScriptSteps
        {
            Steps =
            [
                Marker(ScriptStepKind.Loop), Marker(ScriptStepKind.Otherwise), Marker(ScriptStepKind.EndIf), Marker(ScriptStepKind.If),
                Marker(ScriptStepKind.EndLoop)
            ]
        });
        Order().Should().Be("([])");

        _editor.Open(new ScriptSteps
        {
            Steps =
            [
                Marker(ScriptStepKind.Loop), Marker(ScriptStepKind.If), Marker(ScriptStepKind.EndLoop), new ScriptStep { Text = "x" }
            ]
        });
        Order().Should().Be("([])x", "the step below stays outside");
    }

    [Fact]
    public void ALoopKeepsItsPartsTogether()
    {
        _editor.Choose(0);
        _editor.Add(Marker(ScriptStepKind.Loop));
        AddIf();
        Order().Should().Be("a([])bc");
        StepBlocks.IsInLoop(_editor.Script.Steps, 3).Should().BeTrue("the if is inside the loop");
        StepBlocks.IsInLoop(_editor.Script.Steps, 5).Should().BeFalse();
        StepBlocks.IsInLoop(_editor.Script.Steps, 1).Should().BeFalse();
        _editor.Choose(1);
        _editor.AddOtherwise();
        _editor.Move(true);
        Order().Should().Be("ab([])c", "a loop has no otherwise");
        _editor.Choose(5);
        _editor.Remove();
        Order().Should().Be("ab[]c");
    }

    private void AddIf() => _editor.Add(Marker(ScriptStepKind.If));

    private static ScriptStep Marker(ScriptStepKind kind) => new() { Kind = kind };

    private void Add(string text) => _editor.Add(new ScriptStep { Kind = ScriptStepKind.Say, Text = text });

    private string Order() => string.Concat(_editor.Script.Steps.Select(step => step.Kind switch
    {
        ScriptStepKind.If => "[",
        ScriptStepKind.Otherwise => "|",
        ScriptStepKind.EndIf => "]",
        ScriptStepKind.Loop => "(",
        ScriptStepKind.EndLoop => ")",
        _ => step.Text
    }));
}
