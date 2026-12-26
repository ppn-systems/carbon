// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Forms.Character;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;
using Carbon.Progression.Races;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>
/// The page of the local hero (ADR-074): the name and the race, body, hair, eyes and skin tone chosen ahead of any
/// world, with the hero shown as chosen.
/// </summary>
internal sealed class ProfilePage : IMenuPage
{
    private const int VisibleOptionRows = 6;
    private const int RaceRow = 0;
    private const int BodyRow = 1;
    private const int FirstOptionRow = 2;
    private const float RowPitch = 40f;
    private const float RowHeight = 32f;

    private const int VisibleAppearanceRows = VisibleOptionRows - FirstOptionRow;

    private readonly Func<GameScene> _returnFactory;
    private readonly SharedVectorArt _art;
    private readonly HeroStore _heroes;
    private readonly RaceCatalog _races;
    private readonly CharacterAppearance _appearance = new();
    private readonly CharacterStagePreview _stage;
    private readonly MenuTextField _nameField;
    private readonly MenuPicker[] _rows = CreatePickers();
    private readonly MenuToggle _bodyToggle = new(string.Empty, string.Empty);
    private readonly MenuButton _randomizeButton = new(GameText.Get("character.randomize"), MenuButtonStyle.Secondary);
    private readonly MenuButton _saveButton = new(GameText.Get("profile.save"), MenuButtonStyle.Primary);
    private readonly MenuButton _cancelButton = new(GameText.Get("profile.cancel"), MenuButtonStyle.Secondary);
    private readonly CachedText[] _optionRowText = [new(), new(), new(), new(), new(), new()];
    private readonly CachedText[] _traitIndexText = [new(), new(), new(), new(), new(), new()];

    private RectangleF _stageCard;
    private RectangleF _formCard;
    private RectangleF _optionsBounds;
    private int _pickerFocus = -1;
    private int _optionScroll;
    private float _nameRejectedFor;
    private bool _saveAttempted;

    public ProfilePage(
        HeroStore heroes,
        RaceCatalog races,
        SharedVectorArt art,
        bool menuMotion,
        IUiSoundSink? sounds,
        Func<GameScene> returnFactory)
    {
        _heroes = heroes ?? throw new ArgumentNullException(nameof(heroes));
        _races = races ?? throw new ArgumentNullException(nameof(races));
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _returnFactory = returnFactory ?? throw new ArgumentNullException(nameof(returnFactory));
        _stage = new CharacterStagePreview(menuMotion);
        _appearance.Bind(_races);
        _appearance.ApplyLook(_heroes.Profile.Look);

        string initialName = _heroes.Profile.Name;
        _nameField = new MenuTextField(
            GameText.Get("character.field.name"),
            GameText.Get("character.hint.name"),
            initialName,
            isPassword: false,
            maxLength: AccountRules.MaxCharacterName)
        {
            CharacterTransform = AccountRules.NormalizeCharacterNameChar,
            CharacterFilter = AccountRules.IsCharacterNameChar,
            Icon = MenuFieldIcon.Character,
        };
        _stage.AttachSounds(button => button.Sounds = sounds);
        _randomizeButton.Sounds = sounds;
        _saveButton.Sounds = sounds;
        _cancelButton.Sounds = sounds;
    }

    /// <summary>Gets the configured hero look (tests).</summary>
    internal CharacterLook Look => _appearance.Look;

    /// <summary>Gets the name text field (tests).</summary>
    internal MenuTextField NameField => _nameField;

    /// <summary>Gets the stage facing step index (tests).</summary>
    internal int TurnIndex => _stage.TurnIndex;

    /// <summary>Gets the Save button bounds (tests).</summary>
    internal RectangleF SaveButtonBounds => _saveButton.Bounds;

    /// <summary>Gets the Cancel button bounds (tests).</summary>
    internal RectangleF CancelButtonBounds => _cancelButton.Bounds;

    /// <summary>Gets the Turn Right button bounds (tests).</summary>
    internal RectangleF TurnRightButtonBounds => _stage.TurnRightBounds;

    /// <summary>Gets the Body toggle bounds (tests).</summary>
    internal RectangleF BodyToggleBounds => _bodyToggle.Bounds;

    /// <summary>Gets picker bounds for row <paramref name="row"/> (tests).</summary>
    internal RectangleF OptionBounds(int row) => _rows[row].Bounds;

    /// <inheritdoc/>
    public string Title => GameText.Get("profile.header");

    /// <inheritdoc/>
    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => 104f;

    private int ShownOptionRows => _appearance.Race is null
        ? 0
        : FirstOptionRow + Math.Min(_appearance.OptionCount, VisibleAppearanceRows);

    private bool BodyUsesToggle => _appearance.Race is { Bodies.Count: 2 };

    /// <summary>Readies the page as the screen is entered: the words of its buttons and nothing marked yet.</summary>
    public void Open()
    {
        _stage.RefreshLabels();
        _randomizeButton.Text = GameText.Get("character.randomize");
        _saveButton.Text = GameText.Get("profile.save");
        _cancelButton.Text = GameText.Get("profile.cancel");
        _nameField.IsFocused = false;
        _saveAttempted = false;
        this.RefreshNameFeedback();
    }

    /// <inheritdoc/>
    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        float bandH = MathF.Max(340f, bandBottom - bandTop);

        const float leftW = 300f;
        const float gapX = 20f;
        const float rightW = 440f;
        const float totalW = leftW + gapX + rightW;

        float cardH = MathF.Min(430f, bandH - 28f);
        float startX = MathF.Floor((width - totalW) * 0.5f);
        float cardY = MathF.Floor(bandTop + ((bandH - cardH) * 0.5f));

        _stageCard = new RectangleF(startX, cardY, leftW, cardH);
        _formCard = new RectangleF(startX + leftW + gapX, cardY, rightW, cardH);

        _stage.Layout(in _stageCard);
        _randomizeButton.Bounds = new RectangleF(_stageCard.X + 14f, _stageCard.Bottom - 44f, _stageCard.Width - 28f, 32f);

        _nameField.Bounds = new RectangleF(_formCard.X + 20f, _formCard.Y + 42f, _formCard.Width - 40f, 38f);
        float rowsTop = _formCard.Y + 124f;
        for (int row = 0; row < VisibleOptionRows; row++)
        {
            _rows[row].Bounds = new RectangleF(_formCard.X + 20f, rowsTop + (row * RowPitch), _formCard.Width - 40f, RowHeight);
        }

        _bodyToggle.Bounds = _rows[BodyRow].Bounds;
        _optionsBounds = new RectangleF(_formCard.X + 20f, rowsTop + (FirstOptionRow * RowPitch), _formCard.Width - 40f, VisibleAppearanceRows * RowPitch);

        const float footerGap = 16f;
        const float footerBtnW = 220f;
        float footerY = bandBottom + 24f;
        float footerStartX = MathF.Floor((width - ((footerBtnW * 2f) + footerGap)) * 0.5f);
        _saveButton.Bounds = new RectangleF(footerStartX, footerY, footerBtnW, 40f);
        _cancelButton.Bounds = new RectangleF(footerStartX + footerBtnW + footerGap, footerY, footerBtnW, 40f);

        return new RectangleF(startX, bandTop, totalW, _saveButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    public MenuStep Update(in MenuFrame frame)
    {
        KeyboardSnapshot kb = frame.Keys;
        bool leftDown = frame.LeftDown;
        bool leftPressed = frame.LeftPressed;
        Vector2 mousePos = frame.Pointer;
        float dt = frame.Dt;

        _nameRejectedFor = MathF.Max(0f, _nameRejectedFor - dt);
        _stage.Advance(dt);

        if (kb.IsKeyPressed(Key.Escape) || _cancelButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            return MenuStep.To(_returnFactory);
        }

        _nameField.Update(dt, mousePos, leftPressed);
        this.SyncRows();
        for (int row = 0; row < VisibleOptionRows; row++)
        {
            _rows[row].IsEnabled = this.RowChoiceCount(row) > 1;
            _rows[row].IsFocused = _pickerFocus == row;
        }

        _bodyToggle.IsEnabled = true;
        _bodyToggle.IsFocused = _pickerFocus == BodyRow;

        if (frame.Wheel != 0f && _optionsBounds.Contains(mousePos))
        {
            this.ScrollOptions(frame.Wheel > 0f ? -1 : 1);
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

        if (_pickerFocus >= 0)
        {
            int keyStep = kb.IsKeyPressed(Key.Left) ? -1 : (kb.IsKeyPressed(Key.Right) ? 1 : 0);
            if (keyStep != 0 && this.RowChoiceCount(_pickerFocus) > 1)
            {
                this.CycleRow(_pickerFocus, keyStep);
            }
        }

        _stage.Update(
            mousePos,
            leftDown,
            leftPressed,
            dt,
            allowKeyboardTurn: !_nameField.IsFocused,
            kb.IsKeyPressed(Key.Q),
            kb.IsKeyPressed(Key.E));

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

        if (_randomizeButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            _appearance.Randomize(Random.Shared);
        }

        bool enterKey = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (_saveButton.Update(mousePos, leftDown, leftPressed, dt) || (enterKey && _nameField.IsFocused))
        {
            _saveAttempted = true;
            if (AccountRules.CharacterNameError(_nameField.Text) is null)
            {
                _heroes.Profile.Name = _nameField.Text;
                _heroes.Profile.Look = _appearance.Look;
                _heroes.Save(_heroes.Profile);
                return MenuStep.To(_returnFactory);
            }

            _nameField.IsFocused = true;
        }

        this.RefreshNameFeedback();
        return default;
    }

    /// <inheritdoc/>
    public void AppendChar(char ch)
    {
        if (_nameField.IsFocused && !_nameField.AppendChar(ch))
        {
            _nameRejectedFor = 3f;
        }
    }

    /// <inheritdoc/>
    public void Backspace() => _nameField.Backspace();

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        skin.DrawCard(spriteBatch, in _stageCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        skin.DrawCard(spriteBatch, in _formCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        _stage.DrawSkins(spriteBatch, skin);
        _randomizeButton.DrawSkin(spriteBatch, skin);
        _nameField.DrawSkin(spriteBatch, skin);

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

        _saveButton.DrawSkin(spriteBatch, skin);
        _cancelButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _stage.DrawGeometry(geometry, in _stageCard, _art.Value, _races, _appearance.Look, canvas.Time);
        _randomizeButton.DrawOverlay(geometry);
        _nameField.DrawCursorGeometry(geometry, font);

        for (int row = 0; row < this.ShownOptionRows; row++)
        {
            if (row == BodyRow && this.BodyUsesToggle)
            {
                _bodyToggle.DrawOverlay(geometry);
            }
            else
            {
                _rows[row].DrawOverlay(geometry);
            }
        }

        _saveButton.DrawOverlay(geometry);
        _cancelButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        ColorRgba black = UiPalette.TextOutline;
        _stage.DrawTexts(spriteBatch, font, in _stageCard);
        _randomizeButton.DrawText(spriteBatch, font);
        _nameField.DrawText(spriteBatch, font);

        spriteBatch.DrawOutlinedString(font, GameText.Get("character.appearance"), new Vector2(_formCard.X + 20f, _formCard.Y + 102f), UiPalette.TextWarm, black, 1, 1f);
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

        _saveButton.DrawText(spriteBatch, font);
        _cancelButton.DrawText(spriteBatch, font);
    }

    private void RefreshNameFeedback()
    {
        string? error = AccountRules.CharacterNameError(_nameField.Text);
        if (_nameRejectedFor > 0f)
        {
            _nameField.SetFeedback(FieldFeedback.Error, GameText.Get("character.name.chars"));
        }
        else if (error is not null && _saveAttempted)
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

    private (string LabelKey, string ValueKey) RowKeys(int row)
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

    private int RowChoiceCount(int row)
    {
        RaceDefinition? race = _appearance.Race;
        if (race is null || row >= this.ShownOptionRows)
        {
            return 0;
        }

        return row switch
        {
            RaceRow => _races.Races.Count,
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
                List<RaceDefinition> races = _races.Races;
                for (int i = 0; i < races.Count; i++)
                {
                    if (ReferenceEquals(races[i], race))
                    {
                        return i;
                    }
                }

                return 0;
            case BodyRow:
                BodyTypeDefinition? body = _appearance.Body;
                for (int i = 0; i < race.Bodies.Count; i++)
                {
                    if (ReferenceEquals(race.Bodies[i], body))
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
        if (row == RaceRow)
        {
            _appearance.CycleRace(step);
            this.ClampScroll();
        }
        else if (row == BodyRow)
        {
            _appearance.CycleBody(step);
        }
        else
        {
            _appearance.CycleOption(row - FirstOptionRow + _optionScroll, step);
        }
    }

    private void ScrollOptions(int delta)
    {
        int maxScroll = Math.Max(0, _appearance.OptionCount - VisibleAppearanceRows);
        _optionScroll = Math.Clamp(_optionScroll + delta, 0, maxScroll);
    }

    private void ClampScroll() => this.ScrollOptions(0);
}
