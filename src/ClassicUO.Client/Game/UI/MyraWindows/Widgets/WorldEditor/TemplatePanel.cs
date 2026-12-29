#nullable enable
using System.IO;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers.MapEditing;
using Myra.Graphics2D.UI;

namespace ClassicUO.Game.UI.MyraWindows.Widgets.WorldEditor;

/// <summary>The part of the world editor's window that keeps pieces of the map and takes them out again</summary>
public sealed class TemplatePanel : VerticalStackPanel
{
    private const string FOLDER = "WorldEditorTemplates";
    private const int LIST_HEIGHT = 260;
    private const int NAME_WIDTH = 280;

    private readonly MapEditor _editor;
    private readonly TemplateStore _store = new(Path.Combine(CUOEnviroment.ExecutablePath, "Data", FOLDER));
    private readonly MyraInputBox _name;
    private readonly VerticalStackPanel _list = new() { Spacing = 2 };

    /// <summary>Builds the list</summary>
    /// <param name="editor">What it takes the area from</param>
    public TemplatePanel(MapEditor editor)
    {
        _editor = editor;
        Spacing = 6;
        _name = new MyraInputBox { Width = NAME_WIDTH, HintText = TazLang.Get("worldeditor_template_name", "Name for the chosen area") };

        Widgets.Add(new HorizontalStackPanel
        {
            Spacing = 6,
            Widgets = { _name, new MyraButton(TazLang.Get("worldeditor_template_save", "Save as template"), Save) }
        });
        Widgets.Add(new ScrollViewer { Content = _list, Height = LIST_HEIGHT });
        Refill();
    }

    private void Save()
    {
        string name = _name.Text?.Trim() ?? string.Empty;

        if (!TemplateStore.IsValidName(name))
            _editor.Say(TazLang.Get("worldeditor_template_badname", "Type a name that can be used for a file, without slashes, colons or question marks."));
        else if (_store.Exists(name))
            _editor.Say(TazLang.Get("worldeditor_template_exists", "There is a template with that name already."));
        else if (_editor.Do(_editor.Area.Copy) && _editor.Area.Copied is { } piece)
        {
            bool saved = _store.Save(name, piece);
            _editor.Say(saved ? string.Empty : TazLang.Get("worldeditor_template_failed", "The template couldn't be saved."));

            if (saved)
                _name.Text = string.Empty;

            Refill();
        }
    }

    private void Refill()
    {
        _list.Widgets.Clear();

        foreach (string name in _store.Names())
        {
            _list.Widgets.Add(new HorizontalStackPanel
            {
                Spacing = 6,
                Widgets =
                {
                    new MyraButton(TazLang.Get("worldeditor_template_use", "Use"), () => Use(name)),
                    new MyraButton(TazLang.Get("worldeditor_delete", "Delete"), () => Delete(name)),
                    new MyraLabel(name, MyraLabel.TextStyle.P) { VerticalAlignment = VerticalAlignment.Center }
                }
            });
        }

        if (_list.Widgets.Count == 0)
            _list.Widgets.Add(new MyraLabel(TazLang.Get("worldeditor_template_none", "No templates yet"), MyraLabel.TextStyle.P));
    }

    private void Use(string name)
    {
        if (_store.Load(name) is { } piece)
            _editor.UseTemplate(piece);
        else
        {
            _editor.Say(TazLang.Get("worldeditor_template_unreadable", "That template can't be read."));
            Refill();
        }
    }

    private void Delete(string name) => _ = new MyraDialog(
        TazLang.Get("worldeditor_template_delete", "Delete template"),
        new MyraLabel(TazLang.GetEx("worldeditor_template_confirm", "Delete \"{0}\" for good?", [name]), MyraLabel.TextStyle.P),
        confirmed =>
        {
            if (!confirmed)
                return;

            if (!_store.Delete(name))
                _editor.Say(TazLang.Get("worldeditor_template_notdeleted", "The template couldn't be deleted."));

            Refill();
        }
    );
}
