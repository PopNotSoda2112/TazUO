using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.UI.Controls;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

internal class VersionHistory : NineSliceGump
{
    private ScrollArea _scrollArea;
    private VBoxContainer _vBoxContainer;

    public VersionHistory(World world) : base(world, 0, 0, 400, 300, ModernUIConstants.ModernUIPanel, ModernUIConstants.ModernUIPanel_BorderSize, true, 200, 200)
    {
        CanCloseWithRightClick = true;
        CanMove = true;

        Build();

        CenterXInViewPort();
        CenterYInViewPort();
    }

    private void Build()
    {
        Clear();

        Positioner pos = new(13, 13);

        Add(pos.Position(TextBox.GetOne(TazLang.Get("versionwindow_title"), TrueTypeLoader.EMBEDDED_FONT, 30, Color.White, TextBox.RTLOptions.DefaultCentered(Width))));

        Add(pos.Position(TextBox.GetOne(TazLang.Get("lang_currentversion") + CUOEnviroment.Version, TrueTypeLoader.EMBEDDED_FONT, 20, Color.Orange, TextBox.RTLOptions.DefaultCentered(Width))));

        _scrollArea = new ScrollArea(0, 0, Width - 26, Height - (pos.LastY + pos.LastHeight) - 32, true) { ScrollbarBehaviour = ScrollbarBehaviour.ShowAlways };
        _vBoxContainer = new VBoxContainer(_scrollArea.Width - _scrollArea.ScrollBarWidth());
        _scrollArea.Add(_vBoxContainer);

        _vBoxContainer.Add(TextBox.GetOne(TazLang.Get("versionwindow_desc"), TrueTypeLoader.EMBEDDED_FONT, 15, Color.Orange, TextBox.RTLOptions.Default(_scrollArea.Width - _scrollArea.ScrollBarWidth())));
        _vBoxContainer.Add(pos.PositionExact(new HttpClickableLink(TazLang.Get("versionwindow_releases"), "https://github.com/PopNotSoda2112/Ultima-Unforgotten/releases", Color.Orange, 15), 25, Height - 20));

        Add(pos.Position(_scrollArea));

        Add(pos.PositionExact(new HttpClickableLink(TazLang.Get("versionwindow_basedon"), "https://tazuo.org", Color.Orange, 15), 25, Height - 20));
        Add(pos.PositionExact(new HttpClickableLink(TazLang.Get("versionwindow_discord"), "https://discord.gg/JHSqAcf7XW", Color.Orange, 15), Width - 110, Height - 20));
    }

    protected override void OnResize(int oldWidth, int oldHeight, int newWidth, int newHeight)
    {
        base.OnResize(oldWidth, oldHeight, newWidth, newHeight);
        Build();
    }
}
