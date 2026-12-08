// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Carbon.Progression.Races;
using Silk.NET.Input;

namespace Carbon.Desktop.Ui.Menu.Forms.Character;

/// <summary>
/// Character creator form &amp; appearance selector panel: race/body/option pickers, name input with
/// live validation, fresh-start lore strip, and create/cancel actions.
/// </summary>
internal sealed class CharacterCreatorPanel
{
    public const int VisibleOptionRows = 6;
    private const int RaceRow = 0;
    private const int BodyRow = 1;
    private const int FirstOptionRow = 2;
    private const float SelectorRowStep = 36f;

    public static int VisibleAppearanceRows => VisibleOptionRows - FirstOptionRow;

    private static readonly string[] s_freshStartLines =
    [
        "character_creator.fresh_start.line1",
        "character_creator.fresh_start.line2",
        "character_creator.fresh_start.line3",
        "character_creator.fresh_start.line4",
        "character_creator.fresh_start.line5",
        "character_creator.fresh_start.line6",
        "character_creator.fresh_start.line7",
    ];

    private readonly CharacterAppearance _appearance;
    private readonly CharacterRoster _roster;
    private readonly CharacterRosterRequests _requests;
    private readonly MenuTextField _nameField;
    private readonly MenuButton _backToRosterButton = new(GameText.Get("character.back"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _createButton = new(GameText.Get("character.create"), MenuButtonStyle.PrimaryGold);
    private readonly MenuButton _randomizeBtn = new(GameText.Get("character.randomize"), MenuButtonStyle.NeutralSlate);
    private readonly MenuPicker[] _rows = CreatePickers();
    private readonly MenuToggle _bodyToggle = new(string.Empty, string.Empty);
    private readonly CachedText[] _optionRowText = [new(), new(), new(), new(), new(), new()];
    private readonly CachedText[] _traitIndexText = [new(), new(), new(), new(), new(), new()];

    private RectangleF _appearanceCard;
    private RectangleF _loreStrip;
    private RectangleF _optionsBounds;
    private int _pickerFocus = -1;
    private int _optionScroll;
    private float _nameRejectedFor;
    private bool _createAttempted;

    public CharacterCreatorPanel(
        CharacterAppearance appearance,
        CharacterRoster roster,
        CharacterRosterRequests requests,
        string initialCharacterName)
    {
        _appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _nameField = new MenuTextField(GameText.Get("character.field.name"), GameText.Get("character.hint.name"), initialCharacterName, isPassword: false, maxLength: AccountRules.MaxCharacterName)
        {
            CharacterTransform = AccountRules.NormalizeCharacterNameChar,
            CharacterFilter = AccountRules.IsCharacterNameChar,
            Icon = MenuFieldIcon.Character,
        };
    }

    public MenuTextField NameField => _nameField;

    public int OptionScroll => _optionScroll;

    public bool HandlesHorizontalKeys => _pickerFocus >= 0;

    public void CycleFocusedRowIfNeeded(int step, bool busy)
    {
        if (_pickerFocus >= 0 && step != 0 && !busy && this.RowChoiceCount(_pickerFocus) > 1)
        {
            this.CycleRow(_pickerFocus, step);
        }
    }

    private int ShownOptionRows => _appearance.Race is null
        ? 0
        : FirstOptionRow + Math.Min(_appearance.OptionCount, VisibleAppearanceRows);

    private bool BodyUsesToggle => _appearance.Race is { Bodies.Count: 2 };

    public void TickTimers(float dt) => _nameRejectedFor = MathF.Max(0f, _nameRejectedFor - dt);

    public void OnCharacterReceived(char ch)
    {
        if (!_nameField.AppendChar(ch))
        {
            _nameRejectedFor = 3f;
        }
    }

    public void EnterCreatorMode() => _nameField.IsFocused = true;

    public void ClearFocus() => _nameField.IsFocused = false;

    public void ClampScroll() => this.ScrollOptions(0);

    public void Layout(float ox, float oy)
    {
        _appearanceCard = new RectangleF(ox + 22f, oy + 68f, 270f, 452f);
        for (int row = 0; row < VisibleOptionRows; row++)
        {
            _rows[row].Bounds = new RectangleF(_appearanceCard.X + 16f, _appearanceCard.Y + 44f + (row * SelectorRowStep), _appearanceCard.Width - 32f, 28f);
        }

        _bodyToggle.Bounds = _rows[BodyRow].Bounds;
        _optionsBounds = new RectangleF(_appearanceCard.X + 16f, _appearanceCard.Y + 44f + (FirstOptionRow * SelectorRowStep), _appearanceCard.Width - 32f, VisibleAppearanceRows * SelectorRowStep);
        _randomizeBtn.Bounds = new RectangleF(_appearanceCard.X + 16f, _appearanceCard.Bottom - 48f, _appearanceCard.Width - 32f, 32f);

        float rx = ox + 592f;
        float ry = oy + 68f;
        _nameField.Bounds = new RectangleF(rx + 16f, ry + 48f, 274f, 38f);
        if (_roster.Count > 0)
        {
            _createButton.Bounds = new RectangleF(rx + 16f, ry + 120f, 182f, 44f);
            _backToRosterButton.Bounds = new RectangleF(rx + 206f, ry + 120f, 84f, 44f);
        }
        else
        {
            _createButton.Bounds = new RectangleF(rx + 16f, ry + 120f, 274f, 44f);
        }

        _loreStrip = new RectangleF(rx + 16f, ry + 184f, 274f, 252f);
    }

    /// <summary>Updates creator input; returns <see langword="false"/> if the user pressed Back to return to the roster.</summary>
    public bool Update(in KeyboardSnapshot kb, Vector2 mousePos, float scrollY, bool leftDown, bool leftPressed, float dt, bool busy)
    {
        _nameField.Update(dt, mousePos, leftPressed && !busy);
        this.SyncRows();
        for (int row = 0; row < VisibleOptionRows; row++)
        {
            _rows[row].IsEnabled = !busy && this.RowChoiceCount(row) > 1;
            _rows[row].IsFocused = _pickerFocus == row;
        }

        _bodyToggle.IsEnabled = !busy;
        _bodyToggle.IsFocused = _pickerFocus == BodyRow;

        _randomizeBtn.IsEnabled = !busy;
        _createButton.IsEnabled = !busy && _roster.HasFreeSlot;
        _backToRosterButton.IsEnabled = !busy && _roster.Count > 0;

        if (scrollY != 0f && _optionsBounds.Contains(mousePos))
        {
            this.ScrollOptions(scrollY > 0f ? -1 : 1);
        }

        if (kb.IsKeyPressed(Key.Tab) && this.ShownOptionRows > 0)
        {
            bool back = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
            int count = this.ShownOptionRows + 1;
            int at = _pickerFocus < 0 ? this.ShownOptionRows : _pickerFocus;
            at = (((at + (back ? -1 : 1)) % count) + count) % count;
            _pickerFocus = at == this.ShownOptionRows ? -1 : at;
            _nameField.IsFocused = _pickerFocus < 0;
        }

        if (leftPressed && _nameField.Bounds.Contains(mousePos))
        {
            _pickerFocus = -1;
        }

        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            if (row == BodyRow && this.BodyUsesToggle)
            {
                if (_bodyToggle.Update(mousePos, leftPressed, dt))
                {
                    this.CycleRow(BodyRow, 1);
                }

                continue;
            }

            int step = _rows[row].Update(mousePos, leftDown, leftPressed, dt);
            if (step != 0)
            {
                this.CycleRow(row, step);
            }
        }

        if (_randomizeBtn.Update(mousePos, leftDown, leftPressed, dt))
        {
            _appearance.Randomize(Random.Shared);
        }

        if (_roster.Count > 0 && _backToRosterButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            _nameField.IsFocused = false;
            return false;
        }

        bool enterKey = !busy && (kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter));
        if (_createButton.Update(mousePos, leftDown, leftPressed, dt) || (enterKey && _nameField.IsFocused && _roster.HasFreeSlot))
        {
            _createAttempted = true;
            if (AccountRules.CharacterNameError(_nameField.Text) is null)
            {
                _requests.Create(_nameField.Text, _appearance.Look);
            }
            else
            {
                _nameField.IsFocused = true;
            }
        }

        this.RefreshNameFeedback();
        return true;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        skin.DrawCard(spriteBatch, in _appearanceCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        skin.DrawInset(spriteBatch, in _loreStrip, UiPalette.SlotFill, UiPalette.BorderSubtle);
        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            if (row == BodyRow && this.BodyUsesToggle)
            {
                _bodyToggle.DrawSkin(spriteBatch, skin);
            }
            else
            {
                _rows[row].DrawSkin(spriteBatch, skin);
            }
        }

        _randomizeBtn.DrawSkin(spriteBatch, skin);
        _nameField.DrawSkin(spriteBatch, skin);
        _createButton.DrawSkin(spriteBatch, skin);
        if (_roster.Count > 0)
        {
            _backToRosterButton.DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawGeometry(GeometryBatch batch, BitmapFont font)
    {
        _nameField.DrawCursorGeometry(batch, font);
        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            if (row == BodyRow && this.BodyUsesToggle)
            {
                _bodyToggle.DrawOverlay(batch);
            }
            else
            {
                _rows[row].DrawOverlay(batch);
            }
        }

        _randomizeBtn.DrawOverlay(batch);
        _createButton.DrawOverlay(batch);
        if (_roster.Count > 0)
        {
            _backToRosterButton.DrawOverlay(batch);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        ColorRgba black = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("character_creator.fresh_start"), new Vector2(_loreStrip.X + 12f, _loreStrip.Y + 10f), UiPalette.TextWarm, black, 1, 1f);
        for (int line = 0; line < s_freshStartLines.Length; line++)
        {
            string text = NineSliceUiSkin.TruncateToWidth(font, GameText.Get(s_freshStartLines[line]), _loreStrip.Width - 24f, 1f);
            spriteBatch.DrawOutlinedString(font, text, new Vector2(_loreStrip.X + 12f, _loreStrip.Y + 34f + (line * 21f)), UiPalette.TextMuted, black, 1, 1f);
        }

        spriteBatch.DrawOutlinedString(font, GameText.Get("character.appearance"), new Vector2(_appearanceCard.X + 16f, _appearanceCard.Y + 14f), UiPalette.TextWarm, black, 1, 1f);
        this.SyncRows();
        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            if (row == BodyRow && this.BodyUsesToggle)
            {
                _bodyToggle.DrawText(spriteBatch, font);
            }
            else
            {
                _rows[row].DrawText(spriteBatch, font);
            }
        }

        _randomizeBtn.DrawText(spriteBatch, font);
        _nameField.DrawText(spriteBatch, font);
        _createButton.DrawText(spriteBatch, font);
        if (_roster.Count > 0)
        {
            _backToRosterButton.DrawText(spriteBatch, font);
        }
    }

    public (string LabelKey, string ValueKey) RowKeys(int row)
    {
        RaceDefinition race = _appearance.Race!;
        if (row == RaceRow)
        {
            return ("character_creator.race", race.NameKey);
        }

        if (row == BodyRow)
        {
            return ("character_creator.body", _appearance.Body!.NameKey);
        }

        int option = row - FirstOptionRow + _optionScroll;
        AppearanceOptionDefinition definition = race.Options[option];
        return (definition.NameKey, definition.Choices[_appearance.GetChoice(option)].NameKey);
    }

    private void RefreshNameFeedback()
    {
        string? error = AccountRules.CharacterNameError(_nameField.Text);
        if (_nameRejectedFor > 0f)
        {
            _nameField.SetFeedback(FieldFeedback.Error, GameText.Get("character.name.chars"));
        }
        else if (error is not null && _createAttempted)
        {
            _nameField.SetFeedback(FieldFeedback.Error, GameText.Get(error));
        }
        else if (error is null)
        {
            _nameField.SetFeedback(FieldFeedback.Success, GameText.Get("character.name.ok"));
        }
        else
        {
            _nameField.SetFeedback(FieldFeedback.None, string.Empty);
        }
    }

    private static MenuPicker[] CreatePickers()
    {
        MenuPicker[] rows = new MenuPicker[VisibleOptionRows];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new MenuPicker(1);
        }

        return rows;
    }

    private void SyncRows()
    {
        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            MenuPicker picker = _rows[row];
            int choices = this.RowChoiceCount(row);
            picker.SetCount(Math.Max(1, choices));
            picker.Index = this.RowChoiceIndex(row);
            (string labelKey, string valueKey) = this.RowKeys(row);
            picker.Text = _optionRowText[row].Format("appearance.row", new TextArg("label", GameText.Get(labelKey)), new TextArg("value", GameText.Get(valueKey)));
            picker.IndexText = choices > 1
                ? _traitIndexText[row].Format("character.appearance.index", new TextArg("index", picker.Index + 1), new TextArg("count", choices))
                : string.Empty;
        }

        if (this.BodyUsesToggle)
        {
            RaceDefinition race = _appearance.Race!;
            _bodyToggle.First = GameText.Get(race.Bodies[0].NameKey);
            _bodyToggle.Second = GameText.Get(race.Bodies[1].NameKey);
            _bodyToggle.Selected = this.RowChoiceIndex(BodyRow);
        }
    }

    private int RowChoiceCount(int row)
    {
        RaceDefinition? race = _appearance.Race;
        if (race is null || row >= this.ShownOptionRows)
        {
            return 0;
        }

        return row switch
        {
            RaceRow => _appearance.Catalog!.Races.Count,
            BodyRow => race.Bodies.Count,
            _ => race.Options[row - FirstOptionRow + _optionScroll].Choices.Count,
        };
    }

    private int RowChoiceIndex(int row)
    {
        RaceDefinition? race = _appearance.Race;
        if (race is null)
        {
            return 0;
        }

        switch (row)
        {
            case RaceRow:
                List<RaceDefinition> races = _appearance.Catalog!.Races;
                for (int i = 0; i < races.Count; i++)
                {
                    if (ReferenceEquals(races[i], race))
                    {
                        return i;
                    }
                }

                return 0;
            case BodyRow:
                for (int i = 0; i < race.Bodies.Count; i++)
                {
                    if (ReferenceEquals(race.Bodies[i], _appearance.Body))
                    {
                        return i;
                    }
                }

                return 0;
            default:
                return _appearance.GetChoice(row - FirstOptionRow + _optionScroll);
        }
    }

    private void CycleRow(int row, int step)
    {
        switch (row)
        {
            case RaceRow:
                _appearance.CycleRace(step);
                _optionScroll = 0;
                break;
            case BodyRow:
                _appearance.CycleBody(step);
                break;
            default:
                _appearance.CycleOption(row - FirstOptionRow + _optionScroll, step);
                break;
        }
    }

    private void ScrollOptions(int step) =>
        _optionScroll = Math.Clamp(_optionScroll + step, 0, Math.Max(0, _appearance.OptionCount - VisibleAppearanceRows));
}
