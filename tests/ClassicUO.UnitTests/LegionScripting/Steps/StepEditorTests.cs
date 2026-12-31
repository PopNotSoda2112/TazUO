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
        _editor.Move(1);
        Order().Should().Be("abc", "the last one can't go further");
        _editor.Move(-1);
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

    private void Add(string text) => _editor.Add(new ScriptStep { Kind = ScriptStepKind.Say, Text = text });

    private string Order() => string.Concat(_editor.Script.Steps.Select(step => step.Text));
}
