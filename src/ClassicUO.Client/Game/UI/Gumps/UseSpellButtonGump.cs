// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Xml;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Assets;
using ClassicUO.Common.Enums;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps
{
    public class UseSpellButtonGump : AnchorableGump
    {
        const ushort LOCK_GRAPHIC = 0x1086;

        private GumpPic _background;
        private SpellDefinition _spell;

        private readonly MacroManager _mm;

        public bool ShowEdit =>
            Keyboard.Ctrl && Keyboard.Alt && ProfileManager.CurrentProfile.FastSpellsAssign;

        public UseSpellButtonGump(World world) : base(world,0, 0)
        {
            CanMove = true;
            AcceptMouseInput = true;
            CanCloseWithRightClick = true;
            Width = (int)Math.Round(44 * (ProfileManager.CurrentProfile.SpellIconScale / 100f));
            Height = (int)Math.Round(44 * (ProfileManager.CurrentProfile.SpellIconScale / 100f));
            _mm = world.Macros;
            CanBeLocked = false;
        }

        public UseSpellButtonGump(World world, SpellDefinition spell) : this(world)
        {
            _spell = spell;
            BuildGump();
        }

        public override GumpType GumpType => GumpType.SpellButton;

        public int SpellID => _spell?.ID ?? 0;

        public ushort Hue
        {
            set => _background.Hue = value;
        }

        private void BuildGump()
        {
            CustomSpellIcon icon = SpellsCustom.GetIcon(_spell);
            Add(_background = new GumpPic(0, 0, icon.Graphic, icon.Hue) { AcceptMouseInput = false, Width = Width, Height = Height });

            // Custom spells reuse official IDs, so the ID-based cliloc would name a different spell
            int cliloc = SpellsCustom.Contains(_spell.ID) ? 0 : GetSpellTooltip(_spell.ID);

            if (cliloc != 0)
            {
                SetTooltip(Client.Game.UO.FileManager.Clilocs.GetString(cliloc));
            }
            else if (SpellsCustom.Contains(_spell.ID))
            {
                SetTooltip(_spell.Name);
            }

            if (ProfileManager.CurrentProfile.SpellIcon_DisplayHotkey)
            {
                Macro macro = _mm.FindMacro(FastMacroName);
                if (macro != null)
                {
                    string hotKeyString = "";

                    if (macro.Ctrl)
                        hotKeyString += "Ctrl ";
                    if (macro.Alt)
                        hotKeyString += "Alt ";
                    if (macro.Shift)
                        hotKeyString += "Shift ";
                    if (macro.Key != SDL3.SDL.SDL_Keycode.SDLK_UNKNOWN)
                    {
                        hotKeyString += (char)macro.Key;
                    }
                    else if (macro.MouseButton != MouseButtonType.None)
                    {
                        hotKeyString += macro.MouseButton;
                    }
                    else if (macro.WheelScroll == true)
                    {
                        hotKeyString += macro.WheelScroll;
                    }

                    var hotkeyLabel = new Label(hotKeyString, true, ProfileManager.CurrentProfile.SpellIcon_HotkeyHue, Width, style: FontStyle.BlackBorder);
                    Add(hotkeyLabel);
                }
            }

            AcceptMouseInput = true;
            GroupMatrixWidth = Width;
            GroupMatrixHeight = Height;
            AnchorType = ANCHOR_TYPE.SPELL;

            Alpha += AlphaOffset;
            foreach (Control c in Children)
                c.Alpha += AlphaOffset;
        }

        public override bool Draw(UltimaBatcher2D batcher, int x, int y)
        {
            base.Draw(batcher, x, y);

            if (ShowEdit)
            {
                Vector3 hueVector = ShaderHueTranslator.GetHueVector(0);

                ref readonly SpriteInfo gumpInfo = ref Client.Game.UO.Gumps.GetGump(LOCK_GRAPHIC);

                if (gumpInfo.Texture != null)
                {
                    if (
                        UIManager.MouseOverControl != null
                        && (
                            UIManager.MouseOverControl == this
                            || UIManager.MouseOverControl.RootParent == this
                        )
                    )
                    {
                        hueVector.X = 34;
                        hueVector.Y = 1;
                    }

                    batcher.Draw(
                        gumpInfo.Texture,
                        new Vector2(x + (Width - gumpInfo.UV.Width), y),
                        gumpInfo.UV,
                        hueVector
                    );
                }
            }

            return true;
        }

        // The fast macro is found by name: a custom spell's is "School: Spell", so it can't be taken for an official
        // spell's macro of the same name
        private string FastMacroName => SpellsCustom.Contains(_spell.ID) ? SchoolSpellMacro.FastMacroName(_spell) : _spell.Name;

        private int GetSpellsId()
        {
            int rawSpellId = _spell.ID % 100;
            // Mysticism Spells Id start from 678
            if (rawSpellId > 78)
                return rawSpellId - 78;
            return rawSpellId;
        }

        private static int GetSpellTooltip(int id)
        {
            if (id >= 1 && id <= 64) // Magery
                return 3002011 + (id - 1);

            if (id >= 101 && id <= 117) // necro
                return 1060509 + (id - 101);

            if (id >= 201 && id <= 210) return 1060585 + (id - 201);

            if (Settings.GlobalSettings.CustomServer == Settings.CustomServers.Eventine)
            {
                if (id >= 301 && id <= 322) return 1063816 + (id - 302);

                if (id >= 341 && id <= 354) return 1063580 + (id - 342);
            }

            if (id >= 401 && id <= 406) return 1060595 + (id - 401);

            if (id >= 501 && id <= 508) return 1060610 + (id - 501);

            if (id >= 601 && id <= 616) return 1071026 + (id - 601);

            if (id >= 678 && id <= 693) return 1031678 + (id - 678);

            if (id >= 701 && id <= 745)
            {
                if (id <= 706) return 1115612 + (id - 701);

                if (id <= 745) return 1155896 + (id - 707);
            }

            return 0;
        }

        public override void OnMouseUp(int x, int y, MouseButtonType button)
        {
            base.OnMouseUp(x, y, button);

            Point offset = Mouse.LDragOffset;

            // Official spells come from the Cast Spell action's fixed list, which custom spells aren't on
            if (button == MouseButtonType.Left && ShowEdit)
            {
                Macro mCast = SpellsCustom.Contains(_spell.ID)
                    ? Macro.CreateFastMacro(FastMacroName, SchoolSpellMacro.Create(_spell.ID))
                    : Macro.CreateFastMacro(
                        _spell.Name,
                        MacroType.CastSpell,
                        (MacroSubType)GetSpellsId() + SpellBookDefinition.GetSpellsGroup(_spell.ID)
                    );
                if (_mm.FindMacro(FastMacroName) == null)
                {
                    _mm.MoveToBack(mCast);
                }
                GameActions.OpenMacroGump(World, FastMacroName);
            }

            if (
                ProfileManager.GlobalSettings.SingleClickIconUse
                && button == MouseButtonType.Left
                && Math.Abs(offset.X) < 5
                && Math.Abs(offset.Y) < 5
            )
            {
                GameActions.CastSpell(_spell.ID);
            }
        }

        protected override void OnDragEnd(int x, int y)
        {
            // Dropped on an action bar button: the button takes the spell, and this floating icon goes away. Like any
            // drag, this ends on the release of any mouse button (UIManager.OnMouseButtonUp)
            BarCell cell = FindBarCellUnderCursor();

            if (cell != null && _spell != null && _spell != SpellDefinition.EmptySpell && _spell.ID > 0)
            {
                cell.SetSlot(CounterBarSlot.FromSpell(_spell));
                Dispose();
                return;
            }

            base.OnDragEnd(x, y);
        }

        private BarCell FindBarCellUnderCursor()
        {
            for (Control control = UIManager.GetControlUnder(Mouse.Position, this) as Control; control != null; control = control.Parent as Control)
            {
                if (control is BarCell cell)
                    return cell;
            }

            return null;
        }

        public override bool OnMouseDoubleClick(int x, int y, MouseButtonType button)
        {
            if (
                !ProfileManager.GlobalSettings.SingleClickIconUse
                && button == MouseButtonType.Left
            )
            {
                GameActions.CastSpell(_spell.ID);

                return true;
            }

            return false;
        }

        public override void Save(XmlTextWriter writer)
        {
            base.Save(writer);
            writer.WriteAttributeString("id", _spell.ID.ToString());
        }

        public override void Restore(XmlElement xml)
        {
            base.Restore(xml);
            _spell = SpellDefinition.FullIndexGetSpell(int.Parse(xml.GetAttribute("id")));
            BuildGump();
        }
    }
}
