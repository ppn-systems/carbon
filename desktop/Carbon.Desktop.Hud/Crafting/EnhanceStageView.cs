// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The anvil's stage: the smithy with its hammer, the caption of the outcome in a dark band at its foot.</summary>
internal sealed class EnhanceStageView
{
    private const float BandHeight = 26f;

    private static readonly ColorRgba s_band = new(6, 8, 13, 190);

    private readonly ForgeEnhancementVfx _vfx;
    private readonly CachedText _caption = new();

    public EnhanceStageView(ForgeEnhancementVfx vfx) => _vfx = vfx;

    public void DrawSkin(in ForgeFrame frame)
    {
        if (this.Shown(frame.Forge) != EnhancementOutcome.None)
        {
            frame.Window.Skin.DrawFill(frame.Window.SpriteBatch, this.Band(frame.Forge), s_band);
        }
    }

    public void DrawGeometry(in ForgeFrame frame, in ItemSlot item)
    {
        CompiledItemVectorArt? art = null;
        _ = !item.IsEmpty && frame.Window.Art is { } library && library.TryGetItem(item.ItemId, out art);
        _vfx.Draw(
            frame.Window.Geometry,
            new SmithStageFrame(
                ForgeAnvilLayout.GetStageRect(frame.Forge.Ox, frame.Forge.Oy),
                art,
                ItemEnhancementPolicy.GetUpgradeLevel(in item),
                frame.Forge.Rules.Enchantments.GetGlow(item.Enchantments),
                frame.Window.AnimTime,
                new StageStyle(frame.Window.Quality, frame.Window.ReduceMotion, frame.ReduceFlashes)));
    }

    public void DrawText(in ForgeFrame frame, in ItemSlot item)
    {
        EnhancementOutcome shown = this.Shown(frame.Forge);
        if (shown == EnhancementOutcome.None)
        {
            return;
        }

        byte level = frame.Forge.World.Forge.LastNewLevel;
        if (_vfx.IsPreview)
        {
            // A preview has no server result: label it with the level the chosen item would reach.
            level = ForgeEnhancementVfx.LevelAfter(shown, ItemEnhancementPolicy.GetUpgradeLevel(in item));
        }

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

    private EnhancementOutcome Shown(in ForgeContext context) =>
        _vfx.PlayingOutcome != EnhancementOutcome.None ? _vfx.PlayingOutcome
        : context.World.Forge.FeedbackTimer > 0f && !_vfx.IsActive ? context.World.Forge.LastOutcome
        : EnhancementOutcome.None;

    private RectangleF Band(in ForgeContext context)
    {
        RectangleF stage = ForgeAnvilLayout.GetStageRect(context.Ox, context.Oy);
        return new RectangleF(stage.X, stage.Bottom - BandHeight, stage.Width, BandHeight);
    }
}
