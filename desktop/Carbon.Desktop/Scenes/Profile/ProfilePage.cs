// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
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
    private readonly Func<GameScene> _returnFactory;
    private readonly SharedVectorArt _art;
    private readonly RaceCatalog _races;
    private readonly CharacterAppearance _appearance = new();
    private readonly LookRows _rows;
    private readonly LookRowControls _controls;
    private readonly ProfileName _name;
    private readonly CharacterStagePreview _stage;
    private readonly MenuButton _randomizeButton = new(GameText.Get("character.randomize"), MenuButtonStyle.Secondary);
    private readonly MenuButton _saveButton = new(GameText.Get("profile.save"), MenuButtonStyle.Primary);
    private readonly MenuButton _cancelButton = new(GameText.Get("profile.cancel"), MenuButtonStyle.Secondary);
    private RectangleF _stageCard;
    private RectangleF _formCard;
    private int _pickerFocus = -1;

    public ProfilePage(
        HeroStore heroes,
        RaceCatalog races,
        SharedVectorArt art,
        bool menuMotion,
        IUiSoundSink? sounds,
        Func<GameScene> returnFactory)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        _races = races ?? throw new ArgumentNullException(nameof(races));
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _returnFactory = returnFactory ?? throw new ArgumentNullException(nameof(returnFactory));
        _stage = new CharacterStagePreview(menuMotion);
        _appearance.Bind(_races);
        _appearance.ApplyLook(heroes.Profile.Look);
        _rows = new LookRows(_races, _appearance);
        _controls = new LookRowControls(_rows);
        _name = new ProfileName(heroes);
        _stage.AttachSounds(button => button.Sounds = sounds);
        _randomizeButton.Sounds = sounds;
        _saveButton.Sounds = sounds;
        _cancelButton.Sounds = sounds;
    }

    /// <summary>Gets the configured hero look (tests).</summary>
    internal CharacterLook Look => _appearance.Look;

    /// <summary>Gets the name text field (tests).</summary>
    internal MenuTextField NameField => _name.Field;

    /// <summary>Gets the stage facing step index (tests).</summary>
    internal int TurnIndex => _stage.TurnIndex;

    /// <summary>Gets the Save button bounds (tests).</summary>
    internal RectangleF SaveButtonBounds => _saveButton.Bounds;

    /// <summary>Gets the Cancel button bounds (tests).</summary>
    internal RectangleF CancelButtonBounds => _cancelButton.Bounds;

    /// <summary>Gets the Turn Right button bounds (tests).</summary>
    internal RectangleF TurnRightButtonBounds => _stage.TurnRightBounds;

    /// <summary>Gets the Body toggle bounds (tests).</summary>
    internal RectangleF BodyToggleBounds => _controls.ToggleBounds;

    /// <summary>Gets picker bounds for row <paramref name="row"/> (tests).</summary>
    internal RectangleF OptionBounds(int row) => _controls.Bounds(row);

    /// <inheritdoc/>
    public string Title => GameText.Get("profile.header");

    /// <inheritdoc/>
    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => 104f;

    /// <summary>Readies the page as the screen is entered: the words of its buttons and nothing marked yet.</summary>
    public void Open()
    {
        _stage.RefreshLabels();
        _randomizeButton.Text = GameText.Get("character.randomize");
        _saveButton.Text = GameText.Get("profile.save");
        _cancelButton.Text = GameText.Get("profile.cancel");
        _name.Open();
        _controls.Follow();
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

        _name.Field.Bounds = new RectangleF(_formCard.X + 20f, _formCard.Y + 42f, _formCard.Width - 40f, 38f);
        _controls.Layout(_formCard.X + 20f, _formCard.Y + 124f, _formCard.Width - 40f);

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

        _name.Advance(dt);
        _stage.Advance(dt);

        if (kb.IsKeyPressed(Key.Escape) || _cancelButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            return MenuStep.To(_returnFactory);
        }

        _name.Field.Update(dt, mousePos, leftPressed);
        _controls.Mark(_pickerFocus);
        if (frame.Wheel != 0f && _controls.OptionsBounds.Contains(mousePos))
        {
            _rows.Scroll(frame.Wheel > 0f ? -1 : 1);
        }

        if (kb.IsKeyPressed(Key.Tab) && _rows.Count > 0)
        {
            bool back = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
            int count = _rows.Count + 1;
            int at = _pickerFocus < 0 ? _rows.Count : _pickerFocus;
            at = (((at + (back ? -1 : 1)) % count) + count) % count;
            _pickerFocus = at == _rows.Count ? -1 : at;
            _name.Field.IsFocused = _pickerFocus < 0;
        }

        if (leftPressed && _name.Field.Bounds.Contains(mousePos))
        {
            _pickerFocus = -1;
        }

        if (_pickerFocus >= 0)
        {
            int keyStep = kb.IsKeyPressed(Key.Left) ? -1 : (kb.IsKeyPressed(Key.Right) ? 1 : 0);
            if (keyStep != 0 && _rows.Choices(_pickerFocus) > 1)
            {
                _rows.Step(_pickerFocus, keyStep);
            }
        }

        _stage.Update(
            mousePos,
            leftDown,
            leftPressed,
            dt,
            allowKeyboardTurn: !_name.Field.IsFocused,
            kb.IsKeyPressed(Key.Q),
            kb.IsKeyPressed(Key.E));

        _controls.Update(mousePos, leftDown, leftPressed, dt);

        if (_randomizeButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            _appearance.Randomize(Random.Shared);
        }

        bool enterKey = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (_saveButton.Update(mousePos, leftDown, leftPressed, dt) || (enterKey && _name.Field.IsFocused))
        {
            if (_name.TrySave(_appearance.Look))
            {
                return MenuStep.To(_returnFactory);
            }
        }

        _name.Judge();
        _controls.Follow();
        return default;
    }

    /// <inheritdoc/>
    public void AppendChar(char ch) => _name.Type(ch);

    /// <inheritdoc/>
    public void Backspace() => _name.Field.Backspace();

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        skin.DrawCard(spriteBatch, in _stageCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        skin.DrawCard(spriteBatch, in _formCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        _stage.DrawSkins(spriteBatch, skin);
        _randomizeButton.DrawSkin(spriteBatch, skin);
        _name.Field.DrawSkin(spriteBatch, skin);

        _controls.DrawSkins(spriteBatch, skin);

        _saveButton.DrawSkin(spriteBatch, skin);
        _cancelButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _stage.DrawGeometry(geometry, in _stageCard, _art.Value, _races, _appearance.Look, canvas.Time);
        _randomizeButton.DrawOverlay(geometry);
        _name.Field.DrawCursorGeometry(geometry, font);

        _controls.DrawOverlays(geometry);

        _saveButton.DrawOverlay(geometry);
        _cancelButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        ColorRgba black = UiPalette.TextOutline;
        _stage.DrawTexts(spriteBatch, font, in _stageCard);
        _randomizeButton.DrawText(spriteBatch, font);
        _name.Field.DrawText(spriteBatch, font);

        spriteBatch.DrawOutlinedString(font, GameText.Get("character.appearance"), new Vector2(_formCard.X + 20f, _formCard.Y + 102f), UiPalette.TextWarm, black, 1, 1f);
        _controls.DrawTexts(spriteBatch, font);

        _saveButton.DrawText(spriteBatch, font);
        _cancelButton.DrawText(spriteBatch, font);
    }
}
