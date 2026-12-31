#nullable enable
using System;
using System.Collections.Generic;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>The steps being edited: which one is chosen, what can be undone, and recording into them</summary>
/// <param name="world">Looks up what is recorded</param>
/// <param name="save">Keeps the steps after each change; false when it couldn't</param>
public sealed class StepEditor(IStepWorld world, Func<ScriptSteps, bool> save) : IDisposable
{
    private const int MOST_UNDO = 100;

    private readonly LinkedList<(ScriptSteps Steps, int Chosen)> _undo = [];
    private StepRecorder? _recorder;
    private object? _lastEdit;

    /// <summary>Raised when the steps, the chosen one or recording changed</summary>
    public event Action? Changed;

    /// <summary>The steps</summary>
    public ScriptSteps Script { get; private set; } = new();

    /// <summary>The chosen step's place, or -1</summary>
    public int Chosen { get; private set; } = -1;

    /// <summary>The chosen step, or null</summary>
    public ScriptStep? Step => Chosen >= 0 && Chosen < Script.Steps.Count ? Script.Steps[Chosen] : null;

    /// <summary>Whether actions are being recorded</summary>
    public bool IsRecording => _recorder != null;

    /// <summary>Whether <see cref="Undo"/> has something to take back</summary>
    public bool CanUndo => _undo.Count > 0 && !IsRecording;

    /// <summary>Starts editing other steps, and forgets what could be undone</summary>
    /// <param name="script">The steps</param>
    public void Open(ScriptSteps script)
    {
        StopRecording();
        script.Steps = StepBlocks.Repair(script.Steps);
        Script = script;
        Chosen = script.Steps.Count - 1;
        _undo.Clear();
        _lastEdit = null;
        Changed?.Invoke();
    }

    /// <summary>Chooses a step</summary>
    /// <param name="index">Its place</param>
    public void Choose(int index)
    {
        if (IsRecording || index == Chosen)
            return;

        Chosen = Math.Clamp(index, -1, Script.Steps.Count - 1);
        _lastEdit = null;
        Changed?.Invoke();
    }

    /// <summary>Changes the steps, and saves them</summary>
    /// <param name="change">The change</param>
    /// <param name="edit">
    /// What is being edited, such as a text box. Changes in a row with the same one are undone together.
    /// </param>
    public void Do(Action change, object? edit = null)
    {
        if (IsRecording)
            return;

        if (edit == null || !edit.Equals(_lastEdit))
            Remember();

        _lastEdit = edit;
        change();
        Finish();
    }

    /// <summary>Takes back the last change</summary>
    public void Undo()
    {
        if (!CanUndo)
            return;

        (Script, Chosen) = _undo.Last!.Value;
        _undo.RemoveLast();
        _lastEdit = null;
        Finish();
    }

    /// <summary>Adds a step after the chosen one, and chooses it. An "if" or loop gets its end too.</summary>
    /// <param name="step">The step</param>
    public void Add(ScriptStep step) => Insert(Chosen + 1, StepBlocks.Repair([step]));

    /// <summary>Gives the chosen "if" an "otherwise" when it has none, and chooses that</summary>
    public void AddOtherwise()
    {
        if (Step is { Kind: ScriptStepKind.If } && StepBlocks.Otherwise(Script.Steps, Chosen) < 0)
            Insert(StepBlocks.End(Script.Steps, Chosen), [new ScriptStep { Kind = ScriptStepKind.Otherwise }]);
    }

    /// <summary>Removes the chosen step. Removing an "if" or loop, or its end, keeps the steps inside.</summary>
    public void Remove()
    {
        if (Step == null)
            return;

        Do(() =>
        {
            if (Step.Kind != ScriptStepKind.Otherwise && (StepBlocks.Opens(Step) || StepBlocks.IsMarker(Step)))
                RemoveBlock();
            else
                Script.Steps.RemoveAt(Chosen);

            // The next step is chosen, so that several can be removed one after another
            Chosen = Math.Min(Chosen, Script.Steps.Count - 1);
        });
    }

    /// <summary>Adds the chosen step once more, below it. An "if" or loop is copied with the steps inside.</summary>
    public void Repeat()
    {
        if (Step == null || StepBlocks.IsMarker(Step))
            return;

        int end = StepBlocks.End(Script.Steps, Chosen) + 1;
        var only = new ScriptSteps { Steps = Script.Steps[Chosen..end] };
        Insert(end, only.Copy().Steps);
    }

    /// <summary>Moves the chosen step one place. An "if" or loop takes the steps inside along.</summary>
    /// <param name="down">Down, or up</param>
    public void Move(bool down)
    {
        if (Step == null)
            return;

        int target = StepBlocks.Target(Script.Steps, Chosen, down);

        if (target == Chosen)
            return;

        Do(() =>
        {
            int count = StepBlocks.End(Script.Steps, Chosen) - Chosen + 1;
            List<ScriptStep> moved = Script.Steps.GetRange(Chosen, count);
            Script.Steps.RemoveRange(Chosen, count);
            Script.Steps.InsertRange(target, moved);
            Chosen = target;
        });
    }

    /// <summary>Records what the player does, after the chosen step</summary>
    /// <param name="keepPauses">Whether the player's pauses become steps</param>
    public void StartRecording(bool keepPauses)
    {
        if (IsRecording)
            return;

        Remember();
        _lastEdit = null;
        _recorder = new StepRecorder(world) { KeepPauses = keepPauses };
        ScriptRecorder.Instance.ActionRecorded += OnAction;
        ScriptRecorder.Instance.StartRecording();

        // Without a place to start from, the first tile of a walk would go unheard
        ScriptRecorder.Instance.UpdatePlayerPosition(world.Player.X, world.Player.Y, false);
        Changed?.Invoke();
    }

    /// <summary>Stops recording. The recording is undone as one change.</summary>
    public void StopRecording()
    {
        if (!IsRecording)
            return;

        ScriptRecorder.Instance.ActionRecorded -= OnAction;
        ScriptRecorder.Instance.StopRecording();
        ScriptRecorder.Instance.ClearRecording();
        _recorder = null;
        Finish();
    }

    /// <summary>Stops recording and keeps what was recorded</summary>
    public void Dispose() => StopRecording();

    // Heard on the thread that acts, which is a script's own when one is running
    private void OnAction(object? sender, RecordedAction action) => Game.Managers.MainThreadQueue.InvokeOnMainThread(() =>
    {
        if (_recorder == null)
            return;

        int before = Script.Steps.Count;
        Chosen = _recorder.Record(action, Script.Steps, Chosen + 1) - 1;

        // A longer walk changes the last step only, and is saved with the next one or at the end
        if (Script.Steps.Count != before)
            save(Script);

        Changed?.Invoke();
    });

    private void Insert(int index, List<ScriptStep> steps) => Do(() =>
    {
        Script.Steps.InsertRange(index, steps);
        Chosen = index;
    });

    private void RemoveBlock()
    {
        int start = StepBlocks.Start(Script.Steps, Chosen);
        int otherwise = StepBlocks.Otherwise(Script.Steps, start);
        Script.Steps.RemoveAt(StepBlocks.End(Script.Steps, start));

        if (otherwise >= 0)
            Script.Steps.RemoveAt(otherwise);

        Script.Steps.RemoveAt(start);
        Chosen = start;
    }

    private void Remember()
    {
        _undo.AddLast((Script.Copy(), Chosen));

        if (_undo.Count > MOST_UNDO)
            _undo.RemoveFirst();
    }

    private void Finish()
    {
        save(Script);
        Changed?.Invoke();
    }
}
