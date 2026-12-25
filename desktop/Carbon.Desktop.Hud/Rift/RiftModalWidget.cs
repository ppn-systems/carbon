// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Rift;

/// <summary>
/// The rift window (ADR-106): at the Rift Keeper the tier to open; while an offer stands its level, both rules and who
/// agreed; after a run its result. Everything shown comes from the server.
/// </summary>
internal sealed class RiftModalWidget
{
    private readonly CachedLabel<(int Best, int Taken, int Version)> _limits = new();
    private readonly CachedLabel<(int Tier, int Level, int Version)> _tier = new();
    private readonly CachedLabel<(int Tier, int Level, int Seconds, int Version)> _offer = new();
    private readonly CachedLabel<(string Name, int State, int Version)>[] _members = CachedLabel<(string Name, int State, int Version)>.Rows(RiftWindowLayout.MemberRows);
    private readonly CachedLabel<(int Gold, int Version)> _gold = new();
    private readonly CachedLabel<(int Shards, int Scrolls, int Version)> _items = new();

    /// <summary>The tier the keeper's view opens: the chosen one, kept inside what the player may open.</summary>
    public static int ChosenTier(in RiftView view, int chosen)
    {
        int top = Math.Max(1, (int)view.MaxTier);
        return chosen <= 0 ? top : Math.Min(chosen, top);
    }

    /// <summary>What a click asks for.</summary>
    public static RiftWindowAction HitTest(in RiftView view, in RectangleF panel, Vector2 mouse, int chosen)
    {
        if (!panel.Contains(mouse) || RiftWindowLayout.Close(in panel).Contains(mouse))
        {
            return RiftWindowAction.Close;
        }

        switch (view.Phase)
        {
            case RiftPhase.Offer:
                if (CanAgree(in view) && RiftWindowLayout.Agree(in panel).Contains(mouse))
                {
                    return RiftWindowAction.Agree;
                }

                return RiftWindowLayout.Decline(in panel).Contains(mouse) ? RiftWindowAction.Decline : RiftWindowAction.None;
            case RiftPhase.Ended:
                return RiftWindowLayout.Primary(in panel).Contains(mouse) ? RiftWindowAction.Close : RiftWindowAction.None;
            case RiftPhase.None:
                if (!view.HasProgress)
                {
                    return RiftWindowAction.None;
                }

                if (RiftWindowLayout.TierDown(in panel).Contains(mouse))
                {
                    return ChosenTier(in view, chosen) > 1 ? RiftWindowAction.TierDown : RiftWindowAction.None;
                }

                if (RiftWindowLayout.TierUp(in panel).Contains(mouse))
                {
                    return ChosenTier(in view, chosen) < view.MaxTier ? RiftWindowAction.TierUp : RiftWindowAction.None;
                }

                return RiftWindowLayout.Primary(in panel).Contains(mouse) ? RiftWindowAction.Open : RiftWindowAction.None;
            case RiftPhase.Run:
            default:
                return RiftWindowAction.None;
        }
    }

    /// <summary>Whether the player still has to agree and the tier is within their limit.</summary>
    public static bool CanAgree(in RiftView view) =>
        (view.AgreedMask & (1 << view.SelfIndex)) == 0 && view.Tier <= Math.Max(1, (int)view.MaxTier);

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int chosenTier,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        RiftView view = world.Rift;
        RectangleF panel = RiftWindowLayout.Panel(viewportWidth, viewportHeight);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, in view, in panel, chosenTier, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, font, in view, in panel, chosenTier);
        spriteBatch.End();
    }

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RiftView view, in RectangleF panel, int chosen, Vector2? mouse, bool pointerDown)
    {
        RectangleF close = RiftWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        if (view.Phase == RiftPhase.Offer)
        {
            for (int i = 0; i < 2; i++)
            {
                RectangleF rule = RiftWindowLayout.Rule(in panel, i);
                UiSurface.DrawCard(spriteBatch, skin, in rule);
            }

            RectangleF agree = RiftWindowLayout.Agree(in panel);
            UiButton.Draw(spriteBatch, skin, in agree, UiButtonKind.Primary, UiButton.Resolve(in agree, mouse, pointerDown, CanAgree(in view)));
            RectangleF decline = RiftWindowLayout.Decline(in panel);
            UiButton.Draw(spriteBatch, skin, in decline, UiButtonKind.Danger, UiButton.Resolve(in decline, mouse, pointerDown));
            return;
        }

        if (view.Phase == RiftPhase.None && view.HasProgress)
        {
            RectangleF down = RiftWindowLayout.TierDown(in panel);
            UiButton.Draw(spriteBatch, skin, in down, UiButtonKind.Primary, UiButton.Resolve(in down, mouse, pointerDown, ChosenTier(in view, chosen) > 1));
            RectangleF up = RiftWindowLayout.TierUp(in panel);
            UiButton.Draw(spriteBatch, skin, in up, UiButtonKind.Primary, UiButton.Resolve(in up, mouse, pointerDown, ChosenTier(in view, chosen) < view.MaxTier));
        }

        if (view.Phase == RiftPhase.Ended || view.HasProgress)
        {
            RectangleF primary = RiftWindowLayout.Primary(in panel);
            UiButton.Draw(spriteBatch, skin, in primary, UiButtonKind.Primary, UiButton.Resolve(in primary, mouse, pointerDown));
        }
    }

    private void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RiftView view, in RectangleF panel, int chosen)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float width = panel.Width - 40f;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("rift.title"), panel.X + 16f, panel.Y, width - 40f);
        RectangleF status = RiftWindowLayout.Status(in panel);
        if (view.Error != RiftError.None)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, RiftText.Error(view.Error), in status, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        }

        switch (view.Phase)
        {
            case RiftPhase.Offer:
                this.DrawOffer(spriteBatch, font, in view, in panel, version);
                return;
            case RiftPhase.Ended:
                this.DrawResult(spriteBatch, font, in view, in panel, version);
                return;
            case RiftPhase.None:
                break;
            case RiftPhase.Run:
            default:
                return;
        }

        if (!view.HasProgress)
        {
            RectangleF waiting = RiftWindowLayout.TierText(in panel);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.loading"), in waiting, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            return;
        }

        string limits = _limits.Get(
            (view.BestTier, view.RewardsToday, version),
            static k => GameText.Format("rift.limits", new TextArg("tier", k.Best), new TextArg("taken", k.Taken)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, limits, new Vector2(panel.X + 20f, panel.Y + 56f), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("rift.how"), new Vector2(panel.X + 20f, panel.Y + 86f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        int tier = ChosenTier(in view, chosen);
        string label = _tier.Get(
            (tier, RiftRules.LevelOf(tier), version),
            static k => GameText.Format("rift.tier_level", new TextArg("tier", k.Tier), new TextArg("level", k.Level)));
        RectangleF text = RiftWindowLayout.TierText(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in text, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        RectangleF down = RiftWindowLayout.TierDown(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "-", in down, tier > 1 ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.TitleScale);
        RectangleF up = RiftWindowLayout.TierUp(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "+", in up, tier < view.MaxTier ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.TitleScale);
        RectangleF open = RiftWindowLayout.Primary(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.open"), in open, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
    }

    private void DrawOffer(SpriteBatch spriteBatch, BitmapFont font, in RiftView view, in RectangleF panel, int version)
    {
        ColorRgba outline = UiPalette.TextOutline;
        float width = panel.Width - 40f;
        string head = _offer.Get(
            (view.Tier, view.Level, view.SecondsLeft, version),
            static k => GameText.Format("rift.offer", new TextArg("tier", k.Tier), new TextArg("level", k.Level), new TextArg("seconds", k.Seconds)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, head, new Vector2(panel.X + 20f, panel.Y + 52f), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        for (int i = 0; i < 2; i++)
        {
            RiftModifier modifier = i == 0 ? view.FirstModifier : view.SecondModifier;
            RectangleF card = RiftWindowLayout.Rule(in panel, i);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, RiftText.Name(modifier), new Vector2(card.X + 10f, card.Y + 7f), card.Width - 20f, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, RiftText.Description(modifier), new Vector2(card.X + 10f, card.Y + 30f), card.Width - 20f, UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
        }

        for (int i = 0; i < view.MemberCount && i < RiftWindowLayout.MemberRows; i++)
        {
            int state = (view.AgreedMask & (1 << i)) != 0 ? 1 : (view.AwayMask & (1 << i)) != 0 ? 2 : 0;
            string line = _members[i].Get(
                (view.Member(i), state, version),
                static k => GameText.Format(
                    k.State == 1 ? "rift.member.agreed" : k.State == 2 ? "rift.member.out" : "rift.member.waiting",
                    new TextArg("name", k.Name)));
            RectangleF row = RiftWindowLayout.Member(in panel, i);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, line, new Vector2(row.X + 4f, row.Y + 4f), row.Width, state == 1 ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, UiMetrics.BodyScale);
        }

        RectangleF agree = RiftWindowLayout.Agree(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.agree"), in agree, CanAgree(in view) ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.BodyScale);
        RectangleF decline = RiftWindowLayout.Decline(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.decline"), in decline, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
    }

    /// <summary>
    /// What the result of a cleared run says about its gold: the amount; that the day's rewards are used up when nothing
    /// at all was given; or null when only items were, the gold waiting for room in the wallet (the chat line says why).
    /// </summary>
    internal string? GoldLine(in RiftView view, int version)
    {
        if (view.Gold > 0)
        {
            return _gold.Get((view.Gold, version), static k => GameText.Format("rift.reward", new TextArg("gold", k.Gold)));
        }

        return view.Shards == 0 && view.Scrolls == 0 ? GameText.Get("rift.reward_spent") : null;
    }

    /// <summary>What the result says about the items of the run, or null when there were none.</summary>
    internal string? ItemLine(in RiftView view, int version) => view.Shards == 0 && view.Scrolls == 0
        ? null
        : _items.Get(
            (view.Shards, view.Scrolls, version),
            static k => GameText.Format(k.Scrolls > 0 ? "rift.reward_items_scroll" : "rift.reward_items", new TextArg("shards", k.Shards)));

    private void DrawResult(SpriteBatch spriteBatch, BitmapFont font, in RiftView view, in RectangleF panel, int version)
    {
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF head = new(panel.X + 20f, panel.Y + 90f, panel.Width - 40f, 40f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, RiftText.End(view.EndReason), in head, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        RectangleF body = new(head.X, head.Y + 60f, head.Width, 30f);
        if (view.EndReason == RiftEndReason.Completed)
        {
            string? gold = this.GoldLine(in view, version);
            if (gold is not null)
            {
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, gold, in body, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
            }

            if (this.ItemLine(in view, version) is { } items)
            {
                RectangleF row = new(body.X, body.Y + (gold is null ? 0f : 34f), body.Width, body.Height);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, items, in row, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
                if (view.ItemsMailed)
                {
                    RectangleF second = new(row.X, row.Y + 28f, row.Width, row.Height);
                    NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.reward_mailed"), in second, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
                }
            }
        }
        else
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.nothing_lost"), in body, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        }

        RectangleF close = RiftWindowLayout.Primary(in panel);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("rift.close"), in close, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
    }
}
