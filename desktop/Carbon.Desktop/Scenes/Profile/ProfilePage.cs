// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Localization;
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
    // Below the name field, in the form card: room for the line that answers for the name, then the usual space.
    private const float HeadingY = 112f;
    private const float LookRowsY = 134f;

    private readonly Func<GameScene> _returnFactory;
    private readonly SharedVectorArt _art;
    private readonly RaceCatalog _races;
    private readonly CharacterAppearance _appearance = new();
    private readonly LookRows _rows;
    private readonly LookRowControls _controls;
    private readonly ProfileName _name;
    private readonly CharacterStagePreview _stage;
    private readonly ProfileControls _buttons;
    private RectangleF _stageCard;
    private RectangleF _formCard;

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
        _buttons = new ProfileControls(_name, _rows, _controls, _stage, sounds);
    }

    /// <summary>Gets the configured hero look (tests).</summary>
    internal CharacterLook Look => _appearance.Look;

    /// <summary>Gets the name text field (tests).</summary>
    internal MenuTextField NameField => _name.Field;

    /// <summary>Gets where the heading of the look starts (tests).</summary>
    internal float HeadingTop => _formCard.Y + HeadingY;

    /// <summary>Gets the stage facing step index (tests).</summary>
    internal int TurnIndex => _stage.TurnIndex;

    /// <summary>Gets the Save button bounds (tests).</summary>
    internal RectangleF SaveButtonBounds => _buttons.Save.Bounds;

    /// <summary>Gets the Cancel button bounds (tests).</summary>
    internal RectangleF CancelButtonBounds => _buttons.Cancel.Bounds;

    /// <summary>Gets the Turn Right button bounds (tests).</summary>
    internal RectangleF TurnRightButtonBounds => _stage.TurnRightBounds;

    /// <summary>Gets the Body toggle bounds (tests).</summary>
    internal RectangleF BodyToggleBounds => _controls.ToggleBounds;

    /// <summary>Gets picker bounds for row <paramref name="row"/> (tests).</summary>
    internal RectangleF OptionBounds(int row) => _controls.Bounds(row);

    internal RectangleF SwatchBounds(int row, int choice) => _controls.SwatchBounds(row, choice);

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
        _buttons.RefreshLabels();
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
        _buttons.Randomize.Bounds = new RectangleF(_stageCard.X + 14f, _stageCard.Bottom - 44f, _stageCard.Width - 28f, 32f);

        _name.Field.Bounds = new RectangleF(_formCard.X + 20f, _formCard.Y + 42f, _formCard.Width - 40f, 38f);
        _controls.Layout(_formCard.X + 20f, _formCard.Y + LookRowsY, _formCard.Width - 40f);

        const float footerGap = 16f;
        const float footerBtnW = 220f;
        float footerY = bandBottom + 24f;
        float footerStartX = MathF.Floor((width - ((footerBtnW * 2f) + footerGap)) * 0.5f);
        _buttons.Save.Bounds = new RectangleF(footerStartX, footerY, footerBtnW, 40f);
        _buttons.Cancel.Bounds = new RectangleF(footerStartX + footerBtnW + footerGap, footerY, footerBtnW, 40f);

        return new RectangleF(startX, bandTop, totalW, _buttons.Save.Bounds.Bottom - bandTop);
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

        if (kb.IsKeyPressed(Key.Escape) || _buttons.ClickCancel(in frame))
        {
            return MenuStep.To(_returnFactory);
        }

        _name.Field.Update(dt, mousePos, leftPressed);
        _controls.Enable();
        if (frame.Wheel != 0f && _controls.OptionsBounds.Contains(mousePos))
        {
            _rows.Scroll(frame.Wheel > 0f ? -1 : 1);
        }

        _buttons.Move(in kb, frame.Shift, nameClicked: leftPressed && _name.Field.Bounds.Contains(mousePos));
        if (!_name.Field.IsFocused)
        {
            _stage.TurnByKeys(kb.IsKeyPressed(Key.Q), kb.IsKeyPressed(Key.E));
        }

        _controls.Update(mousePos, leftDown, leftPressed, dt);
        ProfileStop? pressed = _buttons.Update(in frame);
        if (pressed == ProfileStop.Cancel)
        {
            return MenuStep.To(_returnFactory);
        }

        if (pressed == ProfileStop.TurnLeft)
        {
            _stage.Turn(-1);
        }
        else if (pressed == ProfileStop.TurnRight)
        {
            _stage.Turn(1);
        }
        else if (pressed == ProfileStop.Randomize)
        {
            _appearance.Randomize(Random.Shared);
        }

        bool saving = pressed == ProfileStop.Save || (frame.Enter && _name.Field.IsFocused);
        if (saving)
        {
            if (_name.TrySave(_appearance.Look))
            {
                return MenuStep.To(_returnFactory);
            }

            _buttons.FocusName();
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
        _buttons.Randomize.DrawSkin(spriteBatch, skin);
        _name.Field.DrawSkin(spriteBatch, skin);

        _controls.DrawSkins(spriteBatch, skin);

        _buttons.Save.DrawSkin(spriteBatch, skin);
        _buttons.Cancel.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _stage.DrawGeometry(geometry, in _stageCard, _art.Value, _races, _appearance.Look, canvas.Time);
        _buttons.Randomize.DrawOverlay(geometry);
        _name.Field.DrawCursorGeometry(geometry, font);

        _controls.DrawOverlays(geometry);

        _buttons.Save.DrawOverlay(geometry);
        _buttons.Cancel.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        ColorRgba black = UiPalette.TextOutline;
        _stage.DrawTexts(spriteBatch, font, in _stageCard);
        _buttons.Randomize.DrawText(spriteBatch, font);
        _name.Field.DrawText(spriteBatch, font);

        spriteBatch.DrawOutlinedString(font, GameText.Get("character.appearance"), new Vector2(_formCard.X + 20f, this.HeadingTop), UiPalette.TextWarm, black, 1f);
        _controls.DrawTexts(spriteBatch, font);

        _buttons.Save.DrawText(spriteBatch, font);
        _buttons.Cancel.DrawText(spriteBatch, font);
    }
}
