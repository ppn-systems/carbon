// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Ui.Menu.Forms.Character;

/// <summary>
/// Turntable pedestal, turn controls, and live 2.5D hero rig preview rendered on <c>ProfileScene</c>.
/// </summary>
internal sealed class CharacterStagePreview(bool enableMotion)
{
    private const float StageCharacterHeight = 220f;
    private const float PedestalRadius = 82f;
    private const float PedestalDepth = 16f;
    private const float PedestalAspect = 0.3f;

    private static readonly ColorRgba s_stageGlow = new(212, 186, 130, 54);
    private static readonly ColorRgba s_pedestalSide = new(30, 36, 50, 255);
    private static readonly ColorRgba s_pedestalTop = new(52, 60, 78, 255);
    private static readonly ColorRgba s_pedestalRim = new(150, 132, 92, 255);
    private static readonly ColorRgba s_footShadow = new(0, 0, 0, 120);

    private readonly CharacterTurntable _turntable = new(enableMotion);
    private readonly MenuButton _turnLeftBtn = new(GameText.Get("character.turn_left"), MenuButtonStyle.Secondary);
    private readonly MenuButton _turnRightBtn = new(GameText.Get("character.turn_right"), MenuButtonStyle.Secondary);

    public int TurnIndex => _turntable.Index;

    public RectangleF TurnRightBounds => _turnRightBtn.Bounds;

    /// <summary>Gets the button that turns the hero to the left; the page takes its input.</summary>
    public MenuButton TurnLeftButton => _turnLeftBtn;

    /// <summary>Gets the button that turns the hero to the right; the page takes its input.</summary>
    public MenuButton TurnRightButton => _turnRightBtn;

    public void RefreshLabels()
    {
        _turnLeftBtn.Text = GameText.Get("character.turn_left");
        _turnRightBtn.Text = GameText.Get("character.turn_right");
    }

    public void Advance(float dt) => _turntable.Advance(dt);

    public void Layout(in RectangleF stageCard)
    {
        const float gapX = 10f;
        const float buttonH = 32f;
        float halfW = MathF.Floor((stageCard.Width - 28f - gapX) * 0.5f);
        float y = stageCard.Bottom - 86f;
        _turnLeftBtn.Bounds = new RectangleF(stageCard.X + 14f, y, halfW, buttonH);
        _turnRightBtn.Bounds = new RectangleF(stageCard.X + 14f + halfW + gapX, y, stageCard.Right - 14f - (stageCard.X + 14f + halfW + gapX), buttonH);
    }

    /// <summary>Turns the hero by the turn keys: <paramref name="left"/>, <paramref name="right"/> or both.</summary>
    public void TurnByKeys(bool left, bool right)
    {
        if (left)
        {
            _turntable.Turn(-1);
        }

        if (right)
        {
            _turntable.Turn(1);
        }
    }

    /// <summary>Turns the hero <paramref name="step"/> facings.</summary>
    public void Turn(int step) => _turntable.Turn(step);

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _turnLeftBtn.DrawSkin(spriteBatch, skin);
        _turnRightBtn.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        in RectangleF stageCard,
        IVectorArtLibrary? vectorArt,
        RaceCatalog? races,
        CharacterLook previewLook,
        float elapsed)
    {
        Direction8 previewDir = _turntable.Facing;
        Vector2 feet = new(stageCard.X + (stageCard.Width * 0.5f), stageCard.Bottom - 134f);
        DrawPedestal(batch, feet);

        for (int f = 0; f < CharacterTurntable.FacingCount; f++)
        {
            Vector2 dot = new(feet.X - 21f + (f * 14f), feet.Y + PedestalDepth + 18f);
            bool lit = f == _turntable.Index;
            batch.FillCircle(dot, lit ? 3.5f : 2.5f, lit ? UiPalette.BorderActive : UiPalette.BorderSubtle, segments: 10);
        }

        if (vectorArt is not null &&
            CharacterLookResolver.TryResolve(vectorArt, races, previewLook, out CompiledVectorRig? stageRig, out CharacterPalette stagePalette) &&
            stageRig is not null)
        {
            VectorRigRenderer.DrawEntityRig(
                batch,
                stageRig,
                feet,
                previewDir,
                "idle",
                elapsed,
                isNormalized: false,
                targetHeightOverride: StageCharacterHeight,
                hitFlash: 0f,
                equippedItem: null,
                action: default,
                swingTimer: 0f,
                palette: stagePalette,
                equipment: default,
                art: vectorArt);
        }

        _turnLeftBtn.DrawOverlay(batch);
        _turnRightBtn.DrawOverlay(batch);
    }

    private static void DrawPedestal(GeometryBatch batch, Vector2 feet)
    {
        batch.FillRadialGradient(feet + new Vector2(0f, PedestalDepth * 0.5f), PedestalRadius * 1.55f, s_stageGlow, s_stageGlow.WithAlpha(0), 32, PedestalAspect);
        Vector2 bottom = feet + new Vector2(0f, PedestalDepth);
        batch.FillRadialGradient(bottom, PedestalRadius, s_pedestalSide, s_pedestalSide, 32, PedestalAspect);
        batch.FillRectangle(new RectangleF(feet.X - PedestalRadius, feet.Y, PedestalRadius * 2f, PedestalDepth), s_pedestalSide);
        batch.FillRadialGradient(feet, PedestalRadius, s_pedestalTop, s_pedestalRim, 32, PedestalAspect);
        batch.FillRadialGradient(feet, PedestalRadius * 0.92f, s_pedestalTop, s_pedestalTop, 32, PedestalAspect);
        batch.FillRadialGradient(feet, PedestalRadius * 0.45f, s_footShadow, s_footShadow.WithAlpha(0), 24, PedestalAspect);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in RectangleF stageCard)
    {
        ColorRgba black = UiPalette.TextOutline;
        string stageTitle = GameText.Get("character.stage");
        TextMeasureOutcome stSize = font.MeasureString(stageTitle, TextLayoutOptions.Default, 1f);
        spriteBatch.DrawOutlinedString(
            font,
            stageTitle,
            new Vector2(MathF.Floor(stageCard.X + ((stageCard.Width - stSize.Width) * 0.5f)), stageCard.Y + 14f),
            UiPalette.TextPrimary,
            black,
            1,
            1f);

        _turnLeftBtn.DrawText(spriteBatch, font);
        _turnRightBtn.DrawText(spriteBatch, font);
    }
}
