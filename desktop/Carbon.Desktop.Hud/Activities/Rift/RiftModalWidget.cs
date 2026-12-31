// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// The rift window (ADR-106): at the Rift Keeper the tier to open; while an offer stands its level, both rules and who
/// agreed; after a run its result. Everything shown comes from the server.
/// </summary>
internal sealed class RiftModalWidget
{
    private readonly IRiftSession _rift;
    private readonly IWorldInventoryView _inventory;

    internal RiftModalWidget(IRiftSession rift, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _rift = rift;
        _inventory = inventory;
        _page = new RiftOpenPage(inventory, cards);
        _reward = new RewardCells(inventory, cards);
    }

    private readonly RiftOpenPage _page;
    private readonly CachedLabel<(int Tier, int Level, int Version)> _aloneHead = new();
    private readonly CachedLabel<(int Seconds, int Version)> _aloneSeconds = new();
    private readonly CachedLabel<(int Tier, int Level, int Seconds, int Version)> _offer = new();
    private readonly CachedLabel<(string Name, int State, int Version)>[] _members = CachedLabel<(string Name, int State, int Version)>.Rows(RiftWindowLayout.MemberRows);
    private readonly RewardCells _reward;

    /// <summary>Gets whether the hero may open a rift, as of the last <see cref="ReadWhoGoes"/>.</summary>
    public bool MayOpen => _page.Company.MayOpen;

    /// <summary>Reads who would go into a rift opened now.</summary>
    /// <param name="party">The hero's party, or <see langword="null"/>.</param>
    /// <param name="hero">The hero's name.</param>
    /// <param name="worldId">The world the hero stands in.</param>
    public void ReadWhoGoes(PartyView? party, string hero, string worldId) => _page.Company.Read(party, hero, worldId);

    /// <summary>Whether the offer is for the player alone (ADR-189 D2): they alone are asked, and nothing starts by itself.</summary>
    public static bool IsAloneOffer(in RiftView view) => view.Phase == RiftPhase.Offer && view.MemberCount == 1;

    /// <summary>The tier the keeper's view opens: the chosen one, kept inside what the player may open.</summary>
    public static int ChosenTier(in RiftView view, int chosen)
    {
        int top = Math.Max(1, (int)view.MaxTier);
        return chosen <= 0 ? top : Math.Min(chosen, top);
    }

    /// <summary>What a click asks for.</summary>
    public static RiftWindowAction HitTest(in RiftView view, in RectangleF panel, Vector2 mouse, int chosen, bool mayOpen)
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

                return mayOpen && RiftWindowLayout.Primary(in panel).Contains(mouse) ? RiftWindowAction.Open : RiftWindowAction.None;
            case RiftPhase.Run:
            default:
                return RiftWindowAction.None;
        }
    }

    /// <summary>Whether the player still has to agree and the tier is within their limit.</summary>
    public static bool CanAgree(in RiftView view) =>
        (view.AgreedMask & (1 << view.SelfIndex)) == 0 && view.Tier <= Math.Max(1, (int)view.MaxTier);

    public void Render(in HudWindowFrame f, int chosenTier, bool pointerDown)
    {
        RiftView view = _rift.View;
        RectangleF panel = RiftWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        this.FillReward(in f, in view, in panel);
        bool page = view.Phase == RiftPhase.None && view.HasProgress;
        int tier = ChosenTier(in view, chosenTier);
        if (page)
        {
            _page.Prepare(in view, in panel, tier);
        }

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        DrawSkin(in f, in view, in panel, pointerDown);
        if (page)
        {
            _page.DrawSkin(in f, in view, in panel, tier, pointerDown);
        }

        _reward.DrawSkin(in f);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        _reward.DrawGeometry(in f);
        if (page)
        {
            _page.DrawGeometry(in f);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, in view, in panel, pointerDown);
        if (page)
        {
            _page.DrawText(in f, in view, in panel, tier, pointerDown);
        }

        f.SpriteBatch.End();
        if (!(page && _page.DrawItemCard(in f)) && !_reward.DrawCard(in f))
        {
            _reward.HideCard();
        }
    }

    // A cleared rift's shards and scrolls as cells; the gold follows them, so the pair sits in the middle of the window.
    private void FillReward(in HudWindowFrame f, in RiftView view, in RectangleF panel)
    {
        RectangleF line = RiftWindowLayout.Reward(in panel);
        if (view.Phase != RiftPhase.Ended || view.EndReason != RiftEndReason.Completed)
        {
            _reward.Begin(in line, ItemCellSize.Small);
            return;
        }

        int cells = (view.Shards > 0 ? 1 : 0) + (view.Scrolls > 0 ? 1 : 0);
        float money = view.Gold > 0 ? MoneyText.Measure(f.Skin, f.Font, view.Gold) + (cells > 0 ? UiMetrics.Space3 : 0f) : 0f;
        float width = (cells * ItemCell.Small) + (Math.Max(0, cells - 1) * ItemCell.Gap) + money;
        RectangleF centred = new(MathF.Floor(line.Center.X - (width * 0.5f)), line.Y, width, line.Height);
        _reward.Begin(in centred, ItemCellSize.Small);
        this.Add(_inventory, RiftRules.ShardItem, view.Shards);
        this.Add(_inventory, RiftRules.ScrollItem, view.Scrolls);
    }

    private void Add(IWorldInventoryView inventory, string code, int count)
    {
        // The names and art come from the world's catalog, which arrives with the config.
        if (inventory.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry))
        {
            _reward.Add(entry.Id, count);
        }
    }

    private static void DrawSkin(in HudWindowFrame f, in RiftView view, in RectangleF panel, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        Vector2? mouse = f.Mouse;
        RectangleF close = RiftWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        if (view.Phase == RiftPhase.Offer)
        {
            bool alone = IsAloneOffer(in view);
            for (int i = 0; i < 2; i++)
            {
                RectangleF rule = alone ? RiftWindowLayout.AloneRule(in panel, i) : RiftWindowLayout.Rule(in panel, i);
                UiRow.Draw(spriteBatch, skin, in rule, mouse is { } over && rule.Contains(over));
                if (alone)
                {
                    skin.DrawEdge(spriteBatch, in rule, UiSide.Left, UiRow.ChosenBarWidth, UiPalette.Ember);
                }
            }

            for (int i = 0; !alone && i < view.MemberCount && i < RiftWindowLayout.MemberRows; i++)
            {
                RectangleF member = RiftWindowLayout.Member(in panel, i);
                UiRow.Draw(spriteBatch, skin, in member, mouse is { } over && member.Contains(over));
                if ((view.AgreedMask & (1 << i)) != 0)
                {
                    UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Tick, new Vector2(member.X + 12f, member.Center.Y), UiPalette.SuccessText);
                }
            }

            RectangleF agree = RiftWindowLayout.Agree(in panel);
            UiButton.Draw(spriteBatch, skin, in agree, UiButtonKind.Primary, UiButton.Resolve(in agree, mouse, pointerDown, CanAgree(in view)));
            RectangleF decline = RiftWindowLayout.Decline(in panel);
            UiButton.Draw(spriteBatch, skin, in decline, UiButtonKind.Secondary, UiButton.Resolve(in decline, mouse, pointerDown));
            return;
        }

        if (view.Phase == RiftPhase.Ended)
        {
            RectangleF primary = RiftWindowLayout.Primary(in panel);
            UiButton.Draw(spriteBatch, skin, in primary, UiButtonKind.Secondary, UiButton.Resolve(in primary, mouse, pointerDown));
        }
    }

    private void DrawText(in HudWindowFrame f, in RiftView view, in RectangleF panel, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float x = panel.X + UiMetrics.WindowInset;
        float width = panel.Width - (UiMetrics.WindowInset * 2f);
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("rift.title"), x, panel.Y, width - 40f);
        RectangleF status = RiftWindowLayout.Status(in panel);
        if (view.Error != RiftError.None)
        {
            UiText.DrawCenteredText(spriteBatch, font, RiftText.Error(view.Error), in status, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        }

        switch (view.Phase)
        {
            case RiftPhase.Offer:
                this.DrawOffer(in f, in view, in panel, version, pointerDown);
                return;
            case RiftPhase.Ended:
                this.DrawResult(in f, in view, in panel, pointerDown);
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
            UiText.DrawCenteredText(spriteBatch, font, GameText.Get("rift.loading"), in waiting, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
        }
    }

    private void DrawOffer(in HudWindowFrame f, in RiftView view, in RectangleF panel, int version, bool pointerDown)
    {
        if (IsAloneOffer(in view))
        {
            this.DrawAloneOffer(in f, in view, in panel, version, pointerDown);
            return;
        }

        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        string head = _offer.Get(
            (view.Tier, view.Level, view.SecondsLeft, version),
            static k => GameText.Format("rift.offer", new TextArg("tier", k.Tier), new TextArg("level", k.Level), new TextArg("seconds", k.Seconds)));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, head, new Vector2(panel.X + UiMetrics.WindowInset, panel.Y + UiMetrics.WindowContentTop), panel.Width - (UiMetrics.WindowInset * 2f),
            UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        for (int i = 0; i < 2; i++)
        {
            RiftModifier modifier = i == 0 ? view.FirstModifier : view.SecondModifier;
            RectangleF rule = RiftWindowLayout.Rule(in panel, i);
            float width = rule.Width - (UiMetrics.CardInset * 2f);
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, RiftText.Name(modifier), new Vector2(rule.X + UiMetrics.CardInset, rule.Y + 6f), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, RiftText.Description(modifier), new Vector2(rule.X + UiMetrics.CardInset, rule.Y + 26f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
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
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, line, new Vector2(row.X + 24f, MathF.Floor(row.Center.Y - (font.LineHeight * UiMetrics.BodyScale * 0.5f))), row.Width - 28f,
                state == 1 ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, UiMetrics.BodyScale);
        }

        RectangleF agree = RiftWindowLayout.Agree(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("rift.agree"), in agree, UiButton.Resolve(in agree, f.Mouse, pointerDown, CanAgree(in view)));
        RectangleF decline = RiftWindowLayout.Decline(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("rift.decline"), in decline, UiButton.Resolve(in decline, f.Mouse, pointerDown));
    }

    // Alone nobody else is waited for: the two rules get the room, and the player says yes or no (ADR-189 D2).
    private void DrawAloneOffer(in HudWindowFrame f, in RiftView view, in RectangleF panel, int version, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        float x = panel.X + UiMetrics.WindowInset;
        float width = panel.Width - (UiMetrics.WindowInset * 2f);
        string head = _aloneHead.Get(
            (view.Tier, view.Level, version),
            static k => GameText.Format("rift.tier_level", new TextArg("tier", k.Tier), new TextArg("level", k.Level)));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, head, new Vector2(x, panel.Y + UiMetrics.WindowContentTop), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        string seconds = _aloneSeconds.Get(
            (view.SecondsLeft, version), static k => GameText.Format("rift.alone_seconds", new TextArg("seconds", k.Seconds)));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, seconds, new Vector2(x, panel.Y + 70f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        TextLayoutOptions wrap = new(width - (UiMetrics.CardInset * 2f), wordWrap: true);
        for (int i = 0; i < 2; i++)
        {
            RiftModifier modifier = i == 0 ? view.FirstModifier : view.SecondModifier;
            RectangleF rule = RiftWindowLayout.AloneRule(in panel, i);
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, RiftText.Name(modifier), new Vector2(rule.X + UiMetrics.CardInset, rule.Y + 28f),
                wrap.MaxWidth, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
            spriteBatch.DrawOutlinedString(
                font, RiftText.Description(modifier), new Vector2(rule.X + UiMetrics.CardInset, rule.Y + 68f), in wrap, UiPalette.TextPrimary,
                outline, UiMetrics.BodyScale);
        }

        RectangleF enter = RiftWindowLayout.Agree(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("rift.enter"), in enter, UiButton.Resolve(in enter, f.Mouse, pointerDown, CanAgree(in view)));
        RectangleF later = RiftWindowLayout.Decline(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("rift.later"), in later, UiButton.Resolve(in later, f.Mouse, pointerDown));
    }

    /// <summary>
    /// The line under a cleared run that gave nothing at all: the day's rewards are used up. Null otherwise: gold stands
    /// beside the cells as money, and gold that waits for room in the wallet is told by the chat line.
    /// </summary>
    internal static string? SpentLine(in RiftView view) =>
        view.Gold == 0 && view.Shards == 0 && view.Scrolls == 0 ? GameText.Get("rift.reward_spent") : null;

    private void DrawResult(in HudWindowFrame f, in RiftView view, in RectangleF panel, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF head = new(panel.X + UiMetrics.WindowInset, panel.Y + 80f, panel.Width - (UiMetrics.WindowInset * 2f), 40f);
        UiText.DrawCenteredText(spriteBatch, font, RiftText.End(view.EndReason), in head, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        RectangleF body = new(head.X, head.Y + 44f, head.Width, 30f);
        if (view.EndReason != RiftEndReason.Completed)
        {
            UiText.DrawCenteredText(spriteBatch, font, GameText.Get("rift.nothing_lost"), in body, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        }
        else
        {
            if (SpentLine(in view) is { } spent)
            {
                UiText.DrawCenteredText(spriteBatch, font, spent, in body, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            }

            _reward.DrawText(in f);
            RectangleF line = RiftWindowLayout.Reward(in panel);
            if (view.Gold > 0)
            {
                Vector2 money = new(_reward.Count == 0 ? _reward.End : _reward.End + UiMetrics.Space3, line.Center.Y);
                MoneyText.DrawSign(spriteBatch, f.Skin, money, diamond: false);
                MoneyText.DrawText(spriteBatch, f.Skin, font, view.Gold, money, diamond: false);
            }

            if (view.ItemsMailed && _reward.Count > 0)
            {
                RectangleF mailed = new(line.X, line.Bottom + UiMetrics.Space2, line.Width, 20f);
                UiText.DrawCenteredText(spriteBatch, font, GameText.Get("rift.reward_mailed"), in mailed, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            }
        }

        RectangleF close = RiftWindowLayout.Primary(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("rift.close"), in close, UiButton.Resolve(in close, f.Mouse, pointerDown));
    }
}
