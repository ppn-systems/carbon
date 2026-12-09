// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Forms.Character;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Carbon.Progression.Races;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width local Hero Name &amp; Skin profile screen (ADR-074): lets players name their adventurer and customize
/// race, body type, hair, eyes, and skin tone ahead of time from <see cref="StartScene"/> before entering any world.
/// </summary>
internal sealed class ProfileScene : MenuScene
{
    private const int VisibleOptionRows = 6;
    private const int RaceRow = 0;
    private const int BodyRow = 1;
    private const int FirstOptionRow = 2;
    private const float RowPitch = 40f;
    private const float RowHeight = 32f;

    private const int VisibleAppearanceRows = VisibleOptionRows - FirstOptionRow;

    private readonly Func<GameScene> _returnFactory;
    private readonly UiSettings _settings;
    private readonly RaceCatalog _races;
    private readonly CharacterAppearance _appearance = new();
    private readonly CharacterStagePreview _stage;
    private readonly MenuTextField _nameField;
    private readonly MenuPicker[] _rows = CreatePickers();
    private readonly MenuToggle _bodyToggle = new(string.Empty, string.Empty);
    private readonly MenuButton _randomizeButton = new(GameText.Get("character.randomize"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _saveButton = new(GameText.Get("profile.save"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _cancelButton = new(GameText.Get("profile.cancel"), MenuButtonStyle.NeutralSlate);
    private readonly CachedText[] _optionRowText = [new(), new(), new(), new(), new(), new()];
    private readonly CachedText[] _traitIndexText = [new(), new(), new(), new(), new(), new()];

    private RectangleF _stageCard;
    private RectangleF _formCard;
    private RectangleF _optionsBounds;
    private int _pickerFocus = -1;
    private int _optionScroll;
    private float _nameRejectedFor;
    private bool _saveAttempted;

    public ProfileScene(
        MenuFlow flow,
        Func<GameScene>? returnFactory = null,
        UiSettings? settings = null,
        RaceCatalog? races = null)
        : base(nameof(ProfileScene), flow, "profile")
    {
        ArgumentNullException.ThrowIfNull(flow);
        _returnFactory = returnFactory ?? (() => new StartScene(this.Flow));
        _settings = settings ?? flow.LoadProfileSettings();
        _races = races ?? flow.Session.Races.Current ?? RaceCatalog.LoadShippedDefaults();
        _stage = new CharacterStagePreview(flow.Options.MenuMotion);
        _appearance.Bind(_races);
        _appearance.ApplyLook(_settings.GetCharacterLook());

        string initialName = CharacterNameRules.IsValid(_settings.CharacterName)
            ? _settings.CharacterName
            : UiSettings.DefaultCharacterName;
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

    /// <summary>Gets the Randomize button bounds (tests).</summary>
    internal RectangleF RandomizeButtonBounds => _randomizeButton.Bounds;

    /// <summary>Gets the Turn Right button bounds (tests).</summary>
    internal RectangleF TurnRightButtonBounds => _stage.TurnRightBounds;

    /// <summary>Gets the Body toggle bounds (tests).</summary>
    internal RectangleF BodyToggleBounds => _bodyToggle.Bounds;

    /// <summary>Gets picker bounds for row <paramref name="row"/> (tests).</summary>
    internal RectangleF OptionBounds(int row) => _rows[row].Bounds;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => 76f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 104f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get("profile.header");

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    private int ShownOptionRows => _appearance.Race is null
        ? 0
        : FirstOptionRow + Math.Min(_appearance.OptionCount, VisibleAppearanceRows);

    private bool BodyUsesToggle => _appearance.Race is { Bodies.Count: 2 };

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        _stage.AttachSounds(btn => this.AttachSounds(btn));
        _stage.RefreshLabels();
        this.AttachSounds(_randomizeButton, _saveButton, _cancelButton);
        _randomizeButton.Text = GameText.Get("character.randomize");
        _saveButton.Text = GameText.Get("profile.save");
        _cancelButton.Text = GameText.Get("profile.cancel");
        _nameField.IsFocused = false;
        _saveAttempted = false;
        this.RefreshNameFeedback();
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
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
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        _nameRejectedFor = MathF.Max(0f, _nameRejectedFor - dt);
        _stage.Advance(dt);

        if (kb.IsKeyPressed(Key.Escape) || _cancelButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, _returnFactory);
            return;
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

        if (mouse.ScrollDelta.Y != 0f && _optionsBounds.Contains(mousePos))
        {
            this.ScrollOptions(mouse.ScrollDelta.Y > 0f ? -1 : 1);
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
                _settings.CharacterName = _nameField.Text;
                _settings.SetCharacterLook(_appearance.Look);
                _settings.Save();
                ChangeTo(context, _returnFactory);
                return;
            }

            _nameField.IsFocused = true;
        }

        this.RefreshNameFeedback();
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (_nameField.IsFocused && !_nameField.AppendChar(ch))
        {
            _nameRejectedFor = 3f;
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace() => _nameField.Backspace();

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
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
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _stage.DrawGeometry(geometry, in _stageCard, this.Flow.GetOrLoadVectorArt(), _races, _appearance.Look, this.Elapsed);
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
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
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
