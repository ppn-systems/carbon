// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Widgets;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Races;

namespace Carbon.Desktop.Menu.Forms;

/// <summary>
/// Center turntable pedestal, turn controls, and live 2.5D hero rig preview shared by
/// both roster inspection and hero creation on <c>CharacterSelectScene</c>.
/// </summary>
internal sealed class HeroStagePreview(bool enableMotion)
{
    private static readonly uint[] s_classWeapons =
    [
        StarterGameCatalog.IronSword,
        StarterGameCatalog.HuntingBow,
        StarterGameCatalog.ArcaneStaff,
    ];

    private readonly HeroTurntable _turntable = new(enableMotion);
    private readonly MenuButton _turnLeftBtn = new(GameText.Get("character.turn_left"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _turnRightBtn = new(GameText.Get("character.turn_right"), MenuButtonStyle.NeutralSlate);

    public HeroTurntable Turntable => _turntable;

    public int TurnIndex => _turntable.Index;

    public void Advance(float dt) => _turntable.Advance(dt);

    public void SetButtonsEnabled(bool enabled)
    {
        _turnLeftBtn.IsEnabled = enabled;
        _turnRightBtn.IsEnabled = enabled;
    }

    public void Layout(float ox, float oy)
    {
        _turnLeftBtn.Bounds = new RectangleF(ox + 324f, oy + 472f, 112f, 32f);
        _turnRightBtn.Bounds = new RectangleF(ox + 448f, oy + 472f, 112f, 32f);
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

    public void DrawSkins(SpriteBatch spriteBatch, CarbonUiSkin skin)
    {
        _turnLeftBtn.DrawSkin(spriteBatch, skin);
        _turnRightBtn.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        in RectangleF stageCard,
        IVectorArtStore? vectorArt,
        RaceCatalog? races,
        CharacterLook previewLook,
        HeroArchetypeClass previewClass,
        float elapsed)
    {
        Direction8 previewDir = _turntable.Facing;
        float stageCx = stageCard.X + (stageCard.Width * 0.5f);
        float stageCy = stageCard.Y + 270f;
        batch.FillCircle(new Vector2(stageCx, stageCy), 52f, new ColorRgba(212, 186, 130, 18), 26);
        batch.FillCircle(new Vector2(stageCx, stageCy), 44f, new ColorRgba(6, 10, 18, 145), 22);
        batch.DrawCircle(new Vector2(stageCx, stageCy), 45f, CarbonUiPalette.BorderOuter, 22, 1.8f);

        for (int f = 0; f < HeroTurntable.FacingCount; f++)
        {
            Vector2 dot = new(stageCx - 21f + (f * 14f), stageCy + 68f);
            bool lit = f == _turntable.Index;
            batch.FillCircle(dot, lit ? 3.5f : 2.5f, lit ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle, segments: 10);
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
                new Vector2(stageCx, stageCy + 10f),
                previewDir,
                "idle",
                elapsed,
                isNormalized: false,
                targetHeightOverride: 96f,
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

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in RectangleF stageCard)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        string stageTitle = GameText.Get("character.stage");
        TextMeasureOutcome stSize = font.MeasureString(stageTitle, TextLayoutOptions.Default, 1f);
        spriteBatch.DrawOutlinedString(
            font,
            stageTitle,
            new Vector2(MathF.Floor(stageCard.X + ((stageCard.Width - stSize.Width) * 0.5f)), stageCard.Y + 14f),
            CarbonUiPalette.TextPrimary,
            black,
            1,
            1f);

        _turnLeftBtn.DrawText(spriteBatch, font);
        _turnRightBtn.DrawText(spriteBatch, font);
    }
}
