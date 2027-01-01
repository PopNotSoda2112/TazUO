#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Assets;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Network;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>
/// The house designer: styles on the left, their pieces in the middle, the floors on the right, and a bar with the
/// tools and totals along the bottom, which is all that shows while it's folded. Everything is placed for the smallest
/// size, and then stretches to the size the player dragged the window to.
/// </summary>
public sealed class HouseCustomizationGump : Gump
{
    private const int WIDTH = 900, HEIGHT = 306, BAR_HEIGHT = 50;
    private const int MARGIN = 10, INSIDE = 10;
    private const int PANEL_TOP = 42, PANEL_HEIGHT = 214;
    private const int STYLES_WIDTH = 204, PIECES_X = 220, PIECES_WIDTH = 460, FLOORS_X = 686, FLOORS_WIDTH = 204;
    private const int STYLE_ROW = 25, FLOOR_ROW = 27;
    private const int PIECES_INNER_WIDTH = PIECES_WIDTH - INSIDE - 4;
    private const int ROOF_BAR = 42, LOWEST_ROOF = 1, HIGHEST_ROOF = 6;
    private const int SCREEN_MARGIN = 40;
    private const ushort PAINTING = 7028, ARROW = 4005, CROSS = 4017, FOLD = 0x15E2, UNFOLD = 0x15E0;

    private static readonly (CUSTOM_HOUSE_GUMP_STATE State, string Name)[] _tabs =
    [
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_WALL, "walls"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_DOOR, "doors"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_FLOOR, "floors"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_STAIR, "stairs"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_ROOF, "roofs"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_MISC, "extras"),
        (CUSTOM_HOUSE_GUMP_STATE.CHGS_MENU, "design")
    ];

    private static readonly (CUSTOM_HOUSE_FLOOR_VISION_STATE State, string Name)[] _views =
    [
        (CUSTOM_HOUSE_FLOOR_VISION_STATE.CHGVS_NORMAL, "see_all"),
        (CUSTOM_HOUSE_FLOOR_VISION_STATE.CHGVS_TRANSPARENT_CONTENT, "see_faded"),
        (CUSTOM_HOUSE_FLOOR_VISION_STATE.CHGVS_HIDE_CONTENT, "see_floor"),
        (CUSTOM_HOUSE_FLOOR_VISION_STATE.CHGVS_HIDE_ALL, "see_nothing")
    ];

    private static readonly GumpStretch
        _filling = new(0, 0, 100, 100),
        _taller = new(0, 0, 0, 100),
        _middle = new(50, 0, 0, 0),
        _right = new(100, 0, 0, 0),
        _rightAndTaller = new(100, 0, 0, 100),
        _bottom = new(0, 100, 0, 0),
        _bottomAndWider = new(0, 100, 100, 0),
        _bottomMiddle = new(50, 100, 0, 0),
        _bottomRight = new(100, 100, 0, 0);

    /// <summary>Where the open window was last left, so that it opens there again</summary>
    private static Point? _lastPlace;

    private readonly HouseCustomizationManager _house;
    private readonly Dictionary<CUSTOM_HOUSE_GUMP_STATE, List<HouseStyle>> _styles;

    /// <summary>The parts of the panels, which are replaced when what they show changes</summary>
    private readonly List<Control> _stylesPart = [], _piecesPart = [], _floorsPart = [];

    /// <summary>The place of each control in the smallest window, and how it changes in a larger one</summary>
    private readonly Dictionary<Control, (Rectangle Box, GumpStretch Stretch)> _places = [];

    private Point _size;
    private HousePieceLayout _layout;
    private PaintedText? _pieceCount, _doorCount, _worth;
    private (CUSTOM_HOUSE_GUMP_STATE State, int Style) _shown;
    private (string Question, Action Yes)? _question;
    private bool _isFolded, _isSaved;

    /// <param name="world">The world</param>
    /// <param name="serial">The house's foundation</param>
    public HouseCustomizationGump(World world, uint serial) : base(world, serial, 0)
    {
        CanMove = true;
        AcceptMouseInput = true;
        CanCloseWithRightClick = true;
        WantUpdateSize = false;

        _house = new HouseCustomizationManager(world, serial);
        World.CustomHouseManager = _house;
        SetOtherHousesState(false);

        _styles = new Dictionary<CUSTOM_HOUSE_GUMP_STATE, List<HouseStyle>>
        {
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_WALL] = HouseStyles.OfWalls(_house.Walls),
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_DOOR] = HouseStyles.OfDoors(_house.Doors),
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_FLOOR] = HouseStyles.OfFloors(_house.Floors),
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_STAIR] = HouseStyles.OfStairs(_house.Stairs),
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_ROOF] = HouseStyles.OfRoofs(_house.Roofs),
            [CUSTOM_HOUSE_GUMP_STATE.CHGS_MISC] = HouseStyles.OfExtras(_house.Miscs)
        };

        var screen = new Point(ScaleHelper.LogicalWindowWidth, ScaleHelper.LogicalWindowHeight);
        Point wanted = ProfileManager.CurrentProfile?.HouseDesignerSize ?? Point.Zero;
        _size = GumpResizer.Fit(new Point(Math.Max(WIDTH, wanted.X), Math.Max(HEIGHT, wanted.Y)), screen, 1, Smallest);

        Point place = _lastPlace ?? new Point((screen.X - _size.X) / 2, screen.Y - _size.Y - SCREEN_MARGIN);
        X = Math.Clamp(place.X, 0, Math.Max(0, screen.X - _size.X));
        Y = Math.Clamp(place.Y, 0, Math.Max(0, screen.Y - _size.Y));

        Build();
    }

    /// <summary>Where the house's pieces have changed, or the chosen piece: brings the window up to date</summary>
    public void Refresh()
    {
        if (IsDisposed)
            return;

        if (!_isFolded && _shown != (_house.State, _house.Style))
            ShowStyle();

        UpdateTotals();
    }

    public override void Dispose()
    {
        if (IsDisposed)
            return;

        if (ProfileManager.CurrentProfile != null)
            ProfileManager.CurrentProfile.HouseDesignerSize = _size;

        _lastPlace = new Point(X, _isFolded ? Y - FoldedBy : Y);
        SetOtherHousesState(true);
        World.CustomHouseManager = null;
        AsyncNetClient.Socket.Send_CustomHouseBuildingExit(World);
        World.TargetManager.CancelTarget();
        base.Dispose();
    }

    private static Point Smallest => new(WIDTH, HEIGHT);

    private int FoldedBy => _size.Y - BAR_HEIGHT;

    /// <summary>How much larger the window is than its smallest size</summary>
    private Point Gained => new(_size.X - WIDTH, _isFolded ? 0 : _size.Y - HEIGHT);

    private void Resize(Point size)
    {
        _size = size;

        foreach (Control control in _places.Keys)
            Stretch(control);

        if (_styles.TryGetValue(_house.State, out List<HouseStyle>? styles) && ChosenStyle(styles) is { } style && LayoutOf(style) != _layout)
            ShowPieces(style);
    }

    private void Place(Control control, GumpStretch stretch)
    {
        _places[control] = (new Rectangle(control.X, control.Y, control.Width, control.Height), stretch);
        Stretch(control);
        Add(control);
    }

    private void Stretch(Control control)
    {
        (Rectangle smallest, GumpStretch stretch) = _places[control];
        Rectangle box = stretch.Apply(smallest, Point.Zero, Gained, 1);
        control.X = box.X;
        control.Y = box.Y;
        control.Width = box.Width;

        if (control is ScrollArea list)
            list.SetHeight(box.Height);
        else
            control.Height = box.Height;
    }

    private static string Text(string key) => TazLang.Get($"house_designer_{key}");

    private static string Text(string key, params object[] values) => string.Format(Text(key), values);

    private void SetOtherHousesState(bool visible)
    {
        foreach (Multi multi in World.HouseManager.Houses.Where(s => s.Serial != LocalSerial).SelectMany(s => s.Components))
        {
            if (visible)
                multi.State &= ~CUSTOM_HOUSE_MULTI_OBJECT_FLAGS.CHMOF_IGNORE_IN_RENDER;
            else
                multi.State |= CUSTOM_HOUSE_MULTI_OBJECT_FLAGS.CHMOF_IGNORE_IN_RENDER;
        }
    }

    private void Build()
    {
        Clear();
        _places.Clear();
        _stylesPart.Clear();
        _piecesPart.Clear();
        _floorsPart.Clear();

        Width = _size.X;
        Height = _isFolded ? BAR_HEIGHT : _size.Y;

        var box = new Rectangle(0, 0, WIDTH, _isFolded ? BAR_HEIGHT : HEIGHT);
        Place(new FillPicture(PAINTING, 0, box), _filling);
        Place(new PaintedPanel(box, false), _filling);

        if (!_isFolded)
        {
            AddHeader();
            Place(new PaintedPanel(new Rectangle(FLOORS_X, PANEL_TOP, FLOORS_WIDTH, PANEL_HEIGHT)), _rightAndTaller);
            ShowFloors();
            ShowStyle();
        }

        AddBar(box.Height - BAR_HEIGHT + 6);

        if (!_isFolded)
            Add(new GumpResizer(_size, Smallest, new Point(Math.Max(_size.X, ScaleHelper.LogicalWindowWidth), Math.Max(_size.Y, ScaleHelper.LogicalWindowHeight)), Resize));

        UpdateTotals();
    }

    private void AddHeader()
    {
        const int TAB_X = 160, TAB_Y = 8, TAB_WIDTH = 94, TAB_HEIGHT = 26, TAB_STEP = 98;

        Add(new PaintedText(14, 9, Text("title"), PaintedText.TITLE, isBig: true));

        for (int i = 0; i < _tabs.Length; i++)
        {
            (CUSTOM_HOUSE_GUMP_STATE state, string name) = _tabs[i];
            var tab = new PlateButton(new Rectangle(TAB_X + i * TAB_STEP, TAB_Y, TAB_WIDTH, TAB_HEIGHT), () => OpenTab(state), () => _house.State == state, true);
            tab.Add(new PaintedText(TAB_WIDTH / 2, 4, Text($"tab_{name}"), align: TEXT_ALIGN_TYPE.TS_CENTER));
            Place(tab, _middle);
        }

        Place(Icon(WIDTH - 40, TAB_Y, 30, 24, CROSS, Dispose, "close"), _right);
    }

    private void AddBar(int y)
    {
        const int TOOL_WIDTH = 132, TEXT_Y = 9;

        Place(new PaintedPanel(new Rectangle(MARGIN, y, WIDTH - MARGIN * 2, BAR_HEIGHT - 14)), _bottomAndWider);
        Place(Labelled(new Rectangle(14, y + 3, TOOL_WIDTH, 30), "erase", ToggleErasing, () => _house.HasCursor && _house.Erasing, "erase_tip"), _bottom);
        Place(Labelled(new Rectangle(150, y + 3, TOOL_WIDTH, 30), "copy", ToggleCopying, () => _house.HasCursor && _house.SeekTile, "copy_tip"), _bottom);

        Place(new PaintedText(296, y + TEXT_Y, Text("pieces"), PaintedText.HELP), _bottomMiddle);
        Place(_pieceCount = new PaintedText(344, y + TEXT_Y, string.Empty), _bottomMiddle);

        AddHint(new Rectangle(448, y + 4, 128, 28), "doors_tip");
        Place(new PaintedText(450, y + TEXT_Y, Text("doors"), PaintedText.HELP), _bottomMiddle);
        Place(_doorCount = new PaintedText(494, y + TEXT_Y, string.Empty), _bottomMiddle);

        AddHint(new Rectangle(580, y + 4, 168, 28), "worth_tip");
        Place(new PaintedText(582, y + TEXT_Y, Text("worth"), PaintedText.HELP), _bottomMiddle);
        Place(_worth = new PaintedText(628, y + TEXT_Y, string.Empty), _bottomMiddle);

        Place(Labelled(new Rectangle(754, y + 3, 98, 30), "build", () => AsyncNetClient.Socket.Send_CustomHouseCommit(World), null, "build_tip", PaintedText.CHOSEN), _bottomRight);
        Place(Icon(856, y + 8, 22, 20, _isFolded ? UNFOLD : FOLD, ToggleFolded, _isFolded ? "unfold" : "fold"), _bottomRight);
    }

    /// <summary>A button that is only a picture</summary>
    private static PlateButton Icon(int x, int y, int width, int height, ushort graphic, Action clicked, string tip)
    {
        var button = new PlateButton(new Rectangle(x, y, width, height), clicked);
        button.Add(new GumpPic(0, 0, graphic, 0) { AcceptMouseInput = false });
        button.SetTooltip(Text(tip));

        return button;
    }

    /// <summary>A button with an arrow and its name</summary>
    private static PlateButton Labelled(Rectangle box, string name, Action clicked, Func<bool>? isChosen = null, string? tip = null, int colour = PaintedText.NAME)
    {
        var button = new PlateButton(box, clicked, isChosen);
        button.Add(new GumpPic(3, 4, ARROW, 0) { AcceptMouseInput = false });
        button.Add(new PaintedText(38, 6, Text(name), colour));

        if (tip != null)
            button.SetTooltip(Text(tip));

        return button;
    }

    private void AddHint(Rectangle box, string tip)
    {
        var area = new HitBox(box.X, box.Y, box.Width, box.Height, Text(tip), 0f) { CanMove = true };
        Place(area, _bottomMiddle);
    }

    private void UpdateTotals()
    {
        if (_pieceCount == null || _doorCount == null || _worth == null)
            return;

        _house.CountPieces();

        _pieceCount.Text = Text("count", _house.Components, _house.MaxComponets);
        _pieceCount.Colour = _house.Components >= _house.MaxComponets ? PaintedText.WARNING : PaintedText.NAME;
        _doorCount.Text = Text("count", _house.Fixtures, _house.MaxFixtures);
        _doorCount.Colour = _house.Fixtures >= _house.MaxFixtures ? PaintedText.WARNING : PaintedText.NAME;
        _worth.Text = Text("gold", (_house.Components + _house.Fixtures) * HouseCustomizationManager.PIECE_PRICE);
    }

    private void ToggleFolded()
    {
        _isFolded = !_isFolded;
        Y += _isFolded ? FoldedBy : -FoldedBy;
        Y = Math.Max(0, Y);
        Build();
    }

    private void OpenTab(CUSTOM_HOUSE_GUMP_STATE state)
    {
        _question = null;
        _isSaved = false;
        _house.State = state;
        _house.Style = 0;
        World.TargetManager.CancelTarget();
        ShowStyle();
    }

    private void Replace(List<Control> part, params (Control Control, GumpStretch Stretch)[] controls)
    {
        foreach (Control control in part)
        {
            _places.Remove(control);
            control.Dispose();
        }

        part.Clear();

        foreach ((Control control, GumpStretch stretch) in controls)
        {
            part.Add(control);
            Place(control, stretch);
        }
    }

    private HouseStyle? ChosenStyle(List<HouseStyle> styles) => _house.Style >= 0 && _house.Style < styles.Count ? styles[_house.Style] : null;

    private HousePieceLayout LayoutOf(HouseStyle style) => HousePieceLayout.For(style.Rows.Count, PIECES_INNER_WIDTH - ScrollArea.SCROLLBAR_WIDTH + Gained.X);

    /// <summary>Shows the current tab: the list with its chosen style, and that style's pieces</summary>
    private void ShowStyle()
    {
        bool isSameTab = _shown.State == _house.State && _stylesPart.Count > 0;
        _shown = (_house.State, _house.Style);

        if (!_styles.TryGetValue(_house.State, out List<HouseStyle>? styles))
        {
            Replace(_stylesPart);
            ShowDesign();

            return;
        }

        if (!isSameTab)
            Replace(_stylesPart, (new PaintedPanel(new Rectangle(MARGIN, PANEL_TOP, STYLES_WIDTH, PANEL_HEIGHT)), _taller), (StyleList(styles), _taller));

        if (_stylesPart[^1] is SmoothScrollArea list)
            list.BringIntoView(_house.Style * STYLE_ROW, (_house.Style + 1) * STYLE_ROW);

        ShowPieces(ChosenStyle(styles));
    }

    private SmoothScrollArea StyleList(List<HouseStyle> styles)
    {
        var list = new SmoothScrollArea(MARGIN + 4, PANEL_TOP + 5, STYLES_WIDTH - 8, PANEL_HEIGHT - 10);

        for (int i = 0; i < styles.Count; i++)
        {
            int style = i;
            var row = new PlateButton(new Rectangle(0, i * STYLE_ROW, STYLES_WIDTH - 26, STYLE_ROW - 1), () => ChooseStyle(style), () => _house.Style == style);
            row.Add(new PaintedText(6, 3, styles[i].Name));
            list.Add(row);
        }

        return list;
    }

    private void ChooseStyle(int style)
    {
        if (_house.Style == style)
            return;

        _house.Style = style;

        if (!_house.Erasing)
            World.TargetManager.CancelTarget();

        Refresh();
    }

    private void ShowPieces(HouseStyle? style)
    {
        bool isRoof = _house.State == CUSTOM_HOUSE_GUMP_STATE.CHGS_ROOF;
        int height = PANEL_HEIGHT - (isRoof ? ROOF_BAR : 0);
        int pieceHeight = _house.State switch
        {
            CUSTOM_HOUSE_GUMP_STATE.CHGS_DOOR => 104,
            CUSTOM_HOUSE_GUMP_STATE.CHGS_FLOOR or CUSTOM_HOUSE_GUMP_STATE.CHGS_ROOF or CUSTOM_HOUSE_GUMP_STATE.CHGS_STAIR => 70,
            _ => 84
        };

        var list = new SmoothScrollArea(PIECES_X + INSIDE, PANEL_TOP + 5, PIECES_INNER_WIDTH, height - 10);

        if (style != null)
        {
            _layout = LayoutOf(style);
            List<(Point Label, Rectangle[] Pieces)> places = _layout.Place(style.Rows, pieceHeight);

            for (int i = 0; i < places.Count; i++)
            {
                HousePieceRow row = style.Rows[i];
                (Point label, Rectangle[] boxes) = places[i];

                if (row.Label.Length > 0)
                    list.Add(new PaintedText(label.X, label.Y, row.Label, PaintedText.HELP));

                for (int j = 0; j < boxes.Length; j++)
                {
                    list.Add(PieceButton(row.Pieces[j], boxes[j]));

                    if (IsChosen(row.Pieces[j]))
                        list.BringIntoView(boxes[j].Top, boxes[j].Bottom);
                }
            }
        }

        var panel = new PaintedPanel(new Rectangle(PIECES_X, PANEL_TOP, PIECES_WIDTH, PANEL_HEIGHT));
        Replace(_piecesPart, [(panel, _filling), (list, _filling), .. isRoof ? RoofBar(PANEL_TOP + height) : []]);
    }

    private PlateButton PieceButton(HousePiece piece, Rectangle box)
    {
        var button = new PlateButton(box, () => ChoosePiece(piece), () => IsChosen(piece));
        button.Add(new ItemPicture(piece.Graphic, 0, new Rectangle(2, 2, box.Width - 4, box.Height - 4)));
        button.SetTooltip(Text(piece.IsStaircase ? "staircase_price" : "gold", piece.Count * HouseCustomizationManager.PIECE_PRICE, piece.Count));

        return button;
    }

    private bool IsChosen(HousePiece piece) => _house.HasCursor && _house.SelectedGraphic == piece.Graphic && _house.CombinedStair == piece.IsStaircase;

    private void ChoosePiece(HousePiece piece)
    {
        _house.SetTargetMulti();
        _house.CombinedStair = piece.IsStaircase;
        _house.SelectedGraphic = piece.Graphic;
    }

    private (Control, GumpStretch)[] RoofBar(int y)
    {
        const int STEP = 34;

        var controls = new List<(Control, GumpStretch)>
        {
            (new GumpPicTiled(PIECES_X + INSIDE, y, PIECES_WIDTH - INSIDE * 2, 2, 9157), _bottomAndWider),
            (new PaintedText(PIECES_X + INSIDE, y + 12, Text("roof_height")), _bottom)
        };

        for (int i = LOWEST_ROOF; i <= HIGHEST_ROOF; i++)
        {
            int height = i;
            var button = new PlateButton(new Rectangle(PIECES_X + 96 + (i - LOWEST_ROOF) * STEP, y + 9, 30, 24), () => _house.RoofZ = height, () => _house.RoofZ == height, true);
            button.Add(new PaintedText(15, 3, height.ToString(), align: TEXT_ALIGN_TYPE.TS_CENTER));
            controls.Add((button, _bottom));
        }

        return [.. controls];
    }

    private void ShowFloors()
    {
        const int HEADING = 8, FIRST = 34, VIEW_X = 88;

        int left = FLOORS_X + 12, width = FLOORS_WIDTH - 24;

        var controls = new List<Control>
        {
            new PaintedText(left, PANEL_TOP + HEADING, Text("floor"), PaintedText.TITLE),
            new PaintedText(left + width, PANEL_TOP + HEADING, Text("see"), PaintedText.HELP, align: TEXT_ALIGN_TYPE.TS_RIGHT),
            new GumpPicTiled(left, PANEL_TOP + 28, width, 2, 9157)
        };

        for (int i = 0; i < _house.FloorCount; i++)
        {
            int floor = i;
            int y = PANEL_TOP + FIRST + (_house.FloorCount - 1 - i) * FLOOR_ROW;

            var go = new PlateButton(new Rectangle(left - 4, y, VIEW_X, FLOOR_ROW - 2), () => GoToFloor(floor), () => _house.CurrentFloor == floor + 1);
            go.Add(new PaintedText(6, 5, Text("floor_number", floor + 1)));
            controls.Add(go);

            int view = ViewOf(floor);
            var see = new PlateButton(new Rectangle(left + VIEW_X - 2, y, width - VIEW_X + 6, FLOOR_ROW - 2), () => ChangeView(floor));
            see.Add(new PaintedText(width - VIEW_X + 2, 5, Text(_views[view].Name), view == 0 ? PaintedText.NAME : PaintedText.CHOSEN, align: TEXT_ALIGN_TYPE.TS_RIGHT));
            controls.Add(see);
        }

        controls.Add(new GumpPicTiled(left, PANEL_TOP + 146, width, 2, 9157));
        controls.Add(new PaintedText(left, PANEL_TOP + 150, Text("floor_help"), PaintedText.HELP, width));
        Replace(_floorsPart, [.. controls.Select(control => (control, _right))]);
    }

    private int ViewOf(int floor) => Math.Max(0, Array.FindIndex(_views, view => (int)view.State == _house.FloorVisionState[floor]));

    private void ChangeView(int floor)
    {
        _house.FloorVisionState[floor] = (int)_views[(ViewOf(floor) + 1) % _views.Length].State;
        _house.GenerateFloorPlace();
        ShowFloors();
    }

    private void GoToFloor(int floor)
    {
        _house.CurrentFloor = floor + 1;
        AsyncNetClient.Socket.Send_CustomHouseGoToFloor(World, (byte)(floor + 1));

        for (int i = 0; i < _house.FloorVisionState.Length; i++)
            _house.FloorVisionState[i] = (int)CUSTOM_HOUSE_FLOOR_VISION_STATE.CHGVS_NORMAL;

        _house.GenerateFloorPlace();
        ShowFloors();
    }

    private void ToggleErasing()
    {
        bool isErasing = _house.HasCursor && _house.Erasing;
        World.TargetManager.CancelTarget();

        if (isErasing)
            return;

        _house.SetTargetMulti();
        _house.Erasing = true;
    }

    private void ToggleCopying()
    {
        bool isCopying = _house.HasCursor && _house.SeekTile;
        World.TargetManager.CancelTarget();

        if (isCopying)
            return;

        _house.SetTargetMulti();
        _house.SeekTile = true;
    }

    /// <summary>The tab with what can be done to the design as a whole, or a question about it</summary>
    private void ShowDesign()
    {
        const int COLUMN = 332, ROW = 68;

        var controls = new List<(Control, GumpStretch)> { (new PaintedPanel(new Rectangle(MARGIN, PANEL_TOP, FLOORS_X - MARGIN - 6, PANEL_HEIGHT)), _filling) };

        if (_question is { } question)
        {
            controls.Add((new PaintedText(24, PANEL_TOP + 50, question.Question, width: FLOORS_X - 44, align: TEXT_ALIGN_TYPE.TS_CENTER), _middle));
            controls.Add((Labelled(new Rectangle(150, PANEL_TOP + 100, 180, 30), "yes", () => Answer(question.Yes), colour: PaintedText.WARNING), _middle));
            controls.Add((Labelled(new Rectangle(360, PANEL_TOP + 100, 200, 30), "no", () => Answer(null)), _middle));
            Replace(_piecesPart, [.. controls]);

            return;
        }

        AddChoice(0, 0, "save", SaveCopy, _isSaved ? "saved" : "save_help");
        AddChoice(1, 0, "load", () => Ask("load_ask", () => AsyncNetClient.Socket.Send_CustomHouseRestore(World)));
        AddChoice(0, 1, "revert", () => Ask("revert_ask", () => AsyncNetClient.Socket.Send_CustomHouseRevert(World)));
        AddChoice(1, 1, "clear", () => Ask("clear_ask", () => AsyncNetClient.Socket.Send_CustomHouseClear(World)), colour: PaintedText.WARNING);
        AddChoice(0, 2, "redraw", () => AsyncNetClient.Socket.Send_CustomHouseSync(World));
        Replace(_piecesPart, [.. controls]);

        void AddChoice(int column, int row, string name, Action clicked, string? help = null, int colour = PaintedText.NAME)
        {
            int x = 20 + column * COLUMN, y = PANEL_TOP + 8 + row * ROW;
            controls.Add((Labelled(new Rectangle(x, y, 230, 30), name, clicked, colour: colour), default));
            controls.Add((new PaintedText(x + 38, y + 29, Text(help ?? $"{name}_help"), help == "saved" ? PaintedText.CHOSEN : PaintedText.HELP, COLUMN - 50), default));
        }
    }

    private void SaveCopy()
    {
        AsyncNetClient.Socket.Send_CustomHouseBackup(World);
        _isSaved = true;
        ShowDesign();
    }

    private void Ask(string question, Action yes)
    {
        _isSaved = false;
        _question = (Text(question), yes);
        ShowDesign();
    }

    private void Answer(Action? action)
    {
        _question = null;
        action?.Invoke();
        ShowDesign();
    }
}
