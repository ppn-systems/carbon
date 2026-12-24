// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The one question the Skill Master asks before a training is cancelled or finished with diamonds: it names what is lost or
/// spent. It closes by itself when the training it asks about ends.
/// </summary>
internal sealed class TrainingConfirmPopupWidget
{
    private static readonly ColorRgba s_scrimColor = new(6, 8, 14, 188);

    private readonly CachedText _body = new();
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");

    public bool IsOpen { get; private set; }

    /// <summary>Gets the operation the open dialog asks about.</summary>
    public SkillTrainingOp Operation { get; private set; }

    /// <summary>Gets the skill whose training the open dialog asks about.</summary>
    public ushort SkillId { get; private set; }

    public void Open(SkillTrainingOp operation, ushort skillId)
    {
        this.Operation = operation;
        this.SkillId = skillId;
        this.IsOpen = true;
    }

    public void Close() => this.IsOpen = false;

    /// <summary>Handles a click while the dialog is open; a click outside it, or on Back, drops the question.</summary>
    /// <returns>Whether the player confirmed <see cref="Operation"/>.</returns>
    public bool HandleClick(IWorldReadModel world, Vector2 mouse, in PlayerModalLayout layout)
    {
        RectangleF popup = GetPopupRect(in layout);
        if (world.LocalTrainingSkillId != this.SkillId || !popup.Contains(mouse) || GetBackButtonRect(in popup, layout.Scale).Contains(mouse))
        {
            this.Close();
            return false;
        }

        if (!GetConfirmButtonRect(in popup, layout.Scale).Contains(mouse) || !this.CanConfirm(world))
        {
            return false;
        }

        this.Close();
        return true;
    }

    public void DrawOverlay(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        in Matrix4x4 screenProj,
        in PlayerModalLayout layout,
        IWorldReadModel world,
        Vector2? mouse,
        bool pointerDown)
    {
        if (!this.IsOpen)
        {
            return;
        }

        if (world.LocalTrainingSkillId != this.SkillId || !world.Skills.Current.TryGet(this.SkillId, out SkillDefinition? skill))
        {
            this.Close();
            return;
        }

        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF popup = GetPopupRect(in layout);
        RectangleF confirm = GetConfirmButtonRect(in popup, s);
        RectangleF back = GetBackButtonRect(in popup, s);
        bool canConfirm = this.CanConfirm(world);
        bool skipping = this.Operation == SkillTrainingOp.SkipWithDiamonds;

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s_scrimColor);
        UiWindowFrame.DrawDialog(geometryBatch, in popup, skin.SoftShadows);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        UiButton.Draw(spriteBatch, skin, in confirm, skipping ? UiButtonKind.Primary : UiButtonKind.Danger, UiButton.Resolve(in confirm, mouse, pointerDown, canConfirm));
        UiButton.Draw(spriteBatch, skin, in back, UiButtonKind.Secondary, UiButton.Resolve(in back, mouse, pointerDown));
        spriteBatch.End();

        float padX = MathF.Round(14f * s);
        float innerW = popup.Width - (padX * 2f);
        TextArg name = new("name", _skillNames.Text(skill.Code, skill.DisplayName));
        TextArg rank = new("rank", world.LocalTrainingTargetRank);
        string body = skipping
            ? _body.Format("skill_master.skip_confirm_body", name, rank, new TextArg("diamonds", SkillMasterModalWidget.SkipCost(world)))
            : _body.Format("skill_master.cancel_confirm_body", name, rank, new TextArg("tn", PowerNumberFormatter.FormatCompact(SpentPotential(world, skill))));

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        spriteBatch.DrawOutlinedString(
            font,
            GameText.Get(skipping ? "skill_master.skip_confirm_title" : "skill_master.cancel_confirm_title"),
            new Vector2(popup.X + padX, popup.Y + MathF.Round(12f * s)),
            UiPalette.TextWarm,
            black,
            1,
            UiMetrics.TitleScale);
        TextLayoutOptions wrap = new(innerW, wordWrap: true);
        _ = SkillTooltipBuilder.DrawWrappedLine(
            spriteBatch,
            font,
            body,
            popup.X + padX,
            popup.Y + MathF.Round(44f * s),
            innerW,
            in wrap,
            UiMetrics.BodyScale,
            UiPalette.TextPrimary,
            black,
            0f);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("skill_master.confirm_btn"), in confirm, canConfirm ? UiButtonState.Normal : UiButtonState.Disabled);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("skill_master.back_btn"), in back, UiButtonState.Normal);
        spriteBatch.End();
    }

    /// <summary>Gets the Potential the running training cost when it started; a cancel does not return it.</summary>
    internal static ulong SpentPotential(IWorldReadModel world, SkillDefinition skill)
    {
        ProgressionConfig? cfg = world.Progression?.Current;
        return cfg is not null && cfg.SkillTraining.TryGetScaled(world.LocalTrainingTargetRank, skill.TrainingTier, out _, out ulong potential, out _, out _, out _)
            ? potential
            : 0UL;
    }

    internal static RectangleF GetPopupRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float w = MathF.Min(layout.ContentW - MathF.Round(24f * s), MathF.Round(340f * s));
        float h = MathF.Round(150f * s);
        return new RectangleF(layout.Ox + MathF.Round((layout.PanelW - w) * 0.5f), layout.Oy + MathF.Round((layout.PanelH - h) * 0.5f), w, h);
    }

    internal static RectangleF GetConfirmButtonRect(in RectangleF popup, float s)
    {
        float padX = MathF.Round(14f * s);
        float width = MathF.Floor((popup.Width - (padX * 2f) - MathF.Round(10f * s)) * 0.5f);
        float height = MathF.Round(28f * s);
        return new RectangleF(popup.X + padX, popup.Bottom - MathF.Round(12f * s) - height, width, height);
    }

    internal static RectangleF GetBackButtonRect(in RectangleF popup, float s)
    {
        RectangleF confirm = GetConfirmButtonRect(in popup, s);
        return new RectangleF(confirm.Right + MathF.Round(10f * s), confirm.Y, confirm.Width, confirm.Height);
    }

    private bool CanConfirm(IWorldReadModel world) =>
        this.Operation != SkillTrainingOp.SkipWithDiamonds || SkillMasterModalWidget.CanPaySkip(world);
}
