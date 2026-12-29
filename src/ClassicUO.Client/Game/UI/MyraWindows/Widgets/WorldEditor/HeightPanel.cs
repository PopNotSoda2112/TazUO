#nullable enable
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The part of the world editor's window that chooses which heights are shown</summary>
public sealed class HeightPanel : VerticalStackPanel
{
    private const int NUMBER_WIDTH = 60;

    private readonly HeightView _view;
    private readonly MyraCheckButton _isOn;
    private readonly IntegerInputBox _min;
    private readonly IntegerInputBox _max;
    private readonly MyraCheckButton _ground;
    private readonly HorizontalStackPanel _floors;

    private bool _updating;

    /// <summary>Builds the panel</summary>
    /// <param name="editor">What it sets</param>
    public HeightPanel(MapEditor editor)
    {
        _view = editor.View;
        Spacing = 4;

        _isOn = MyraCheckButton.CreateWithCallback(_view.IsOn, isOn =>
        {
            if (_updating)
                return;

            // Every height is no range to begin with
            if (isOn && _view is { MinZ: sbyte.MinValue, MaxZ: sbyte.MaxValue })
                editor.ShowOwnFloor();
            else
                _view.Turn(isOn);
        }, TazLang.Get("worldeditor_view", "Show only heights"));

        _min = Number(_view.MinZ);
        _max = Number(_view.MaxZ);
        _ground = MyraCheckButton.CreateWithCallback(_view.ShowsAllGround, shows =>
        {
            if (!_updating)
                _view.ShowAllGround(shows);
        }, TazLang.Get("worldeditor_view_ground", "and all ground"));

        _floors = new HorizontalStackPanel
        {
            Spacing = 2,
            Widgets =
            {
                new MyraButton(TazLang.Get("worldeditor_view_own", "The floor I'm on"), editor.ShowOwnFloor),
                new MyraButton(TazLang.Get("worldeditor_view_up", "Floor up"), () => _view.MoveBy(1)),
                new MyraButton(TazLang.Get("worldeditor_view_down", "Floor down"), () => _view.MoveBy(-1))
            }
        };

        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 6,
            Widgets = { _isOn, _min, new MyraLabel(TazLang.Get("worldeditor_area_to", "to"), MyraLabel.TextStyle.P), _max, _ground }
        });
        Widgets.Add(_floors);
        Refresh();
    }

    /// <summary>Shows how the view is set now</summary>
    public void Refresh()
    {
        _updating = true;
        _floors.Visible = _ground.Visible = _view.IsOn;

        if (_isOn.IsChecked != _view.IsOn)
            _isOn.IsChecked = _view.IsOn;

        if (_ground.IsChecked != _view.ShowsAllGround)
            _ground.IsChecked = _view.ShowsAllGround;

        if (_min.Value != _view.MinZ)
            _min.Value = _view.MinZ;

        if (_max.Value != _view.MaxZ)
            _max.Value = _view.MaxZ;

        _updating = false;
    }

    private IntegerInputBox Number(int value)
    {
        var box = new IntegerInputBox { MinValue = sbyte.MinValue, MaxValue = sbyte.MaxValue, Width = NUMBER_WIDTH, Value = value };
        box.ValueChanged += (_, _) =>
        {
            if (!_updating)
                _view.SetRange(_min.Value, _max.Value);
        };

        return box;
    }
}
