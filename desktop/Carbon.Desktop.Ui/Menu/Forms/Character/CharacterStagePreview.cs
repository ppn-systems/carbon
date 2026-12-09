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
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Progression.Races;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Ui.Menu.Forms.Character;

/// <summary>
/// Center turntable pedestal, turn controls, and live 2.5D hero rig preview shared by
/// both roster inspection and hero creation on <c>CharacterSelectScene</c>.
/// </summary>
internal sealed class CharacterStagePreview(bool enableMotion)
{
    private static readonly uint[] s_classWeapons =
    [
        StarterGameCatalog.IronSword,
        StarterGameCatalog.HuntingBow,
        StarterGameCatalog.ArcaneStaff,
    ];

    private const float PedestalRadius = 86f;
    private const float PedestalDepth = 16f;
    private const float PedestalAspect = 0.3f;

    private static readonly ColorRgba s_stageGlow = new(212, 186, 130, 54);
    private static readonly ColorRgba s_pedestalSide = new(30, 36, 50, 255);
    private static readonly ColorRgba s_pedestalTop = new(52, 60, 78, 255);
    private static readonly ColorRgba s_pedestalRim = new(150, 132, 92, 255);
    private static readonly ColorRgba s_footShadow = new(0, 0, 0, 120);

    private readonly CharacterTurntable _turntable = new(enableMotion);
    private readonly MenuButton _turnLeftBtn = new(GameText.Get("character.turn_left"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _turnRightBtn = new(GameText.Get("character.turn_right"), MenuButtonStyle.NeutralSlate);

    public CharacterTurntable Turntable => _turntable;

    public int TurnIndex => _turntable.Index;

    public void Advance(float dt) => _turntable.Advance(dt);

    public void SetButtonsEnabled(bool enabled)
    {
        _turnLeftBtn.IsEnabled = enabled;
        _turnRightBtn.IsEnabled = enabled;
    }

    public void Layout(Vector2 origin)
    {
        _turnLeftBtn.Bounds = CharacterSelectLayout.GetTurnButtonRect(origin, right: false);
        _turnRightBtn.Bounds = CharacterSelectLayout.GetTurnButtonRect(origin, right: true);
    }

    public void Update(Vector2 mousePos, bool leftDown, bool leftPressed, float dt, bool allowKeyboardTurn, bool qPressed, bool ePressed)
    {
        if (allowKeyboardTurn)
        {
            if (qPressed)
            {
                _turntable.Turn(-1);
            }

            if (ePressed)
            {
                _turntable.Turn(1);
            }
        }

        if (_turnLeftBtn.Update(mousePos, leftDown, leftPressed, dt))
        {
            _turntable.Turn(-1);
        }

        if (_turnRightBtn.Update(mousePos, leftDown, leftPressed, dt))
        {
            _turntable.Turn(1);
        }
    }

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
        HeroArchetypeClass previewClass,
        float elapsed)
    {
        Direction8 previewDir = _turntable.Facing;
        Vector2 feet = CharacterSelectLayout.GetStageFeet(in stageCard);
        DrawPedestal(batch, feet);

        for (int f = 0; f < CharacterTurntable.FacingCount; f++)
        {
            Vector2 dot = new(feet.X - 21f + (f * 14f), feet.Y + PedestalDepth + 30f);
            bool lit = f == _turntable.Index;
            batch.FillCircle(dot, lit ? 3.5f : 2.5f, lit ? UiPalette.BorderActive : UiPalette.BorderSubtle, segments: 10);
        }

        if (vectorArt is not null &&
            CharacterLookResolver.TryResolve(vectorArt, races, previewLook, out CompiledVectorRig? stageRig, out CharacterPalette stagePalette) &&
            stageRig is not null)
        {
            CompiledItemVectorArt? weaponArt = null;
            VisualEquipmentLoadout previewLoadout = default;
            if ((int)previewClass < s_classWeapons.Length)
            {
                uint starterWeaponId = s_classWeapons[(int)previewClass];
                _ = vectorArt.TryGetItem(starterWeaponId, out weaponArt);
                previewLoadout = new VisualEquipmentLoadout(
                    HeadId: (ushort)StarterGameCatalog.LeatherCap,
                    ChestId: (ushort)StarterGameCatalog.LeatherTunic,
                    LegsId: 0,
                    FeetId: (ushort)StarterGameCatalog.LeatherBoots,
                    WeaponId: (ushort)starterWeaponId,
                    WeaponUpgradeLevel: 0);
            }

            VectorRigRenderer.DrawEntityRig(
                batch,
                stageRig,
                feet,
                previewDir,
                "idle",
                elapsed,
                isNormalized: false,
                targetHeightOverride: CharacterSelectLayout.StageCharacterHeight,
                hitFlash: 0f,
                equippedItem: weaponArt,
                action: default,
                swingTimer: 0f,
                palette: stagePalette,
                equipment: previewLoadout,
                art: vectorArt);
        }

        _turnLeftBtn.DrawOverlay(batch);
        _turnRightBtn.DrawOverlay(batch);
    }

    /// <summary>
    /// A round stone pedestal seen from above at an angle: a warm light pool on the card, the drum's side, and the top
    /// disc the hero stands on, with a soft shadow under the feet.
    /// </summary>
    private static void DrawPedestal(GeometryBatch batch, Vector2 feet)
    {
        batch.FillRadialGradient(feet + new Vector2(0f, PedestalDepth * 0.5f), PedestalRadius * 1.6f, s_stageGlow, s_stageGlow.WithAlpha(0), 32, PedestalAspect);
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
