// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>The anvil's stage: the smithy with its hammer, the caption of the outcome in a dark band at its foot.</summary>
internal sealed class EnhanceStageView
{
    private const float BandHeight = 26f;

    private static readonly ColorRgba s_band = new(6, 8, 13, 190);

    private readonly ForgeEnhancementVfx _vfx;
    private readonly CachedText _caption = new();
    private readonly CachedLabel<int> _gained = new();

    private readonly IWorldEconomyView _economy;

    public EnhanceStageView(ForgeEnhancementVfx vfx, IWorldEconomyView economy)
    {
        _vfx = vfx;
        _economy = economy;
    }

    /// <param name="frame">The window's frame.</param>
    /// <param name="item">The piece on the anvil.</param>
    /// <param name="captioned">Whether the stage names the outcome itself; a told series takes the place of the caption.</param>
    public void DrawGeometry(in ForgeFrame frame, in ItemSlot item, bool captioned = true)
    {
        CompiledItemVectorArt? art = null;
        _ = !item.IsEmpty && frame.Window.Art is { } library && library.TryGetItem(item.ItemId, out art);
        _vfx.Draw(
            frame.Window.Geometry,
            new SmithStageFrame(
                ForgeAnvilLayout.GetStageRect(frame.Forge.Ox, frame.Forge.Oy),
                art,
                item.UpgradeLevel,
                frame.Forge.Rules.Enchantments.GetGlow(item.Enchantments),
                frame.Window.AnimTime,
                new StageStyle(frame.Window.Quality, frame.Window.ReduceMotion, frame.ReduceFlashes)));

        // Over the smithy, so that the caption reads against it.
        if (captioned && this.Shown() != EnhancementOutcome.None)
        {
            RectangleF band = this.Band(frame.Forge);
            frame.Window.Geometry.FillRectangle(in band, s_band);
        }
    }

    /// <summary>Gets the level the outcome leaves; a preview has no server result and shows what the piece would reach.</summary>
    internal static byte LevelShown(ForgeEnhancementVfx vfx, IForgeSession forge, EnhancementOutcome outcome, byte from) =>
        vfx.IsPreview ? ForgeEnhancementVfx.LevelAfter(outcome, from) : forge.LastNewLevel;

    public void DrawText(in ForgeFrame frame, in ItemSlot item, bool captioned = true)
    {
        this.DrawGained(in frame, item.UpgradeLevel);
        EnhancementOutcome shown = this.Shown();
        if (!captioned || shown == EnhancementOutcome.None)
        {
            return;
        }

        byte level = LevelShown(_vfx, _economy.Forge, shown, item.UpgradeLevel);
        RectangleF band = this.Band(frame.Forge);
        UiText.DrawCenteredTruncatedText(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            ForgeOutcomeStyle.DescribeOutcome(_caption, shown, level),
            in band,
            band.Width - UiMetrics.Space4,
            ForgeOutcomeStyle.OutcomeTextColor(shown),
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    // After the last blow of a success the new level stands over the piece.
    private void DrawGained(in ForgeFrame frame, byte from)
    {
        float since = _vfx.OutcomeSeconds - ForgeEnhancementVfx.NewLevelSeconds;
        if (_vfx.PlayingOutcome != EnhancementOutcome.Success || since < 0f)
        {
            return;
        }

        string text = _gained.Get(LevelShown(_vfx, _economy.Forge, EnhancementOutcome.Success, from), static l => $"+{l}");
        float scale = UiMetrics.TitleScale * ForgeNumberMotion.Scale(since, frame.Window.ReduceMotion);
        float width = frame.Window.Font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        RectangleF stage = ForgeAnvilLayout.GetStageRect(frame.Forge.Ox, frame.Forge.Oy);
        frame.Window.SpriteBatch.DrawOutlinedString(
            frame.Window.Font,
            text,
            new Vector2(MathF.Floor(stage.X + ((stage.Width - width) * 0.5f)), stage.Y + UiMetrics.Space2),
            ForgeOutcomeStyle.OutcomeTextColor(EnhancementOutcome.Success),
            UiPalette.TextOutline,
            scale);
    }

    private EnhancementOutcome Shown() =>
        _vfx.PlayingOutcome != EnhancementOutcome.None ? _vfx.PlayingOutcome
        : _economy.Forge.FeedbackTimer > 0f && !_vfx.IsActive ? _economy.Forge.LastOutcome
        : EnhancementOutcome.None;

    private RectangleF Band(in ForgeContext context)
    {
        RectangleF stage = ForgeAnvilLayout.GetStageRect(context.Ox, context.Oy);
        return new RectangleF(stage.X, stage.Bottom - BandHeight, stage.Width, BandHeight);
    }
}
