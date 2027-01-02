// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Common.Frames;

namespace Carbon.App.Hud.Common.Toasts;

/// <summary>
/// Where each top-centre card starts, so no two cover each other and the hero stays clear: a card moves up as far as the
/// cards above it allow. A banner that would end lower than <see cref="LowestShare"/> of the screen waits
/// (<see cref="TopBannerQueue"/>). The navigation banner at the right goes under whatever is wide enough to reach it.
/// </summary>
internal sealed class TopCardStack
{
    private const float Gap = 6f;

    internal const float ConnectionTop = 8f;
    internal const float TopMargin = 14f;

    /// <summary>How far down the screen the stack reaches at most, as a share of its height.</summary>
    internal const float LowestShare = 0.32f;

    /// <summary>How far down the screen the name of a land of the underworld stands, as a share of its height.</summary>
    internal const float DeepTopShare = 0.22f;

    // The smear behind the name of a land reaches this far under its card.
    private const float DeepSpill = 16f;

    private readonly TopBannerQueue _banners = new();
    private float _cursor;
    private float _reach;
    private float _sideBottom;

    public float Connection { get; private set; } = ConnectionTop;

    public float ModSync { get; private set; } = ConnectionTop;

    public float Target { get; private set; } = TopMargin;

    public float Instance { get; private set; } = TopMargin;

    public float Defence { get; private set; } = TopMargin;

    public float LevelUp { get; private set; } = TopMargin;

    public float WorldEvent { get; private set; } = TopMargin;

    public float Achievement { get; private set; } = TopMargin;

    public float Village { get; private set; } = TopMargin;

    /// <summary>Gets where the name of a land of the underworld starts.</summary>
    public float Deep { get; private set; } = TopMargin;

    /// <summary>Gets where the duel's banner starts.</summary>
    public float Duel { get; private set; } = TopMargin;

    /// <summary>Gets the foot of the lowest card (0 when none shows).</summary>
    public float Bottom { get; private set; }

    /// <summary>Gets the highest a card at the side may start, clear of the wide centre cards (0 when none reaches it).</summary>
    public float SideTop => _sideBottom > 0f ? _sideBottom + Gap : 0f;

    /// <summary>Gets whether <paramref name="banner"/> waits for room.</summary>
    public bool IsHeld(TopBanner banner) => _banners.IsHeld(banner);

    /// <summary>Gets whether <paramref name="banner"/> gave its place to one that waited long enough.</summary>
    public bool IsEvicted(TopBanner banner) => _banners.IsEvicted(banner);

    /// <summary>Places the cards. <paramref name="sideReach"/> is the half width from which a card reaches the side card.</summary>
    public void Arrange(in TopCards cards, float sideReach, int viewportHeight, float frameDt, float taken = 0f)
    {
        // What already stands at the top, as the ping line does, is not covered.
        _cursor = taken > 0f ? taken + Gap : 0f;
        _sideBottom = 0f;
        this.Bottom = 0f;
        _reach = sideReach;
        _ = this.Place(cards.War, RightColumnLayout.TopMargin);
        this.Duel = this.Place(cards.Duel, TopMargin);
        this.Connection = this.Place(cards.Connection, ConnectionTop);
        this.ModSync = this.Place(cards.ModSync, ConnectionTop);
        this.Target = this.Place(cards.Target, TopMargin);
        this.Instance = this.Place(cards.Instance, TopMargin);
        this.Defence = this.Place(cards.Defence, TopMargin);
        this.PlaceBanners(in cards, viewportHeight, frameDt);
    }

    private void PlaceBanners(in TopCards cards, int viewportHeight, float frameDt)
    {
        float lowest = viewportHeight * LowestShare;
        ReadOnlySpan<TopCard> banners = [cards.LevelUp, cards.WorldEvent, cards.Achievement, cards.Village, cards.Deep];
        Span<bool> present = stackalloc bool[5];
        for (int i = 0; i < banners.Length; i++)
        {
            present[i] = banners[i].Height > 0f;
            if (!present[i])
            {
                _banners.Leave((TopBanner)i);
            }
        }

        Span<TopBanner> order = stackalloc TopBanner[5];
        int count = _banners.Order(present, order);
        Span<float> tops = [TopMargin, TopMargin, TopMargin, TopMargin, TopMargin];
        for (int i = 0; i < count; i++)
        {
            TopBanner banner = order[i];
            TopCard card = banners[(int)banner];
            // The name of a land of the underworld stands lower than a banner: in the upper third.
            bool deep = banner == TopBanner.Deep;
            float own = deep ? DeepTop(viewportHeight, cards.DeepUnder, card.Height) : TopMargin;
            float top = MathF.Max(own, _cursor);
            bool onThePlate = deep && cards.DeepUnder > 0f && top + card.Height + DeepSpill > cards.DeepUnder;
            if (onThePlate || (top + card.Height > lowest && !_banners.IgnoresRoom(banner)))
            {
                _banners.Hold(banner, frameDt);
                continue;
            }

            tops[(int)banner] = this.Place(card, own);
            _banners.Show(banner, frameDt);
        }

        this.LevelUp = tops[(int)TopBanner.LevelUp];
        this.WorldEvent = tops[(int)TopBanner.WorldEvent];
        this.Achievement = tops[(int)TopBanner.Achievement];
        this.Village = tops[(int)TopBanner.Village];
        this.Deep = tops[(int)TopBanner.Deep];
    }

    // In the upper third, and higher still where the hero's name plate stands high.
    private static float DeepTop(int viewportHeight, float under, float height)
    {
        float top = viewportHeight * DeepTopShare;
        if (under > 0f)
        {
            top = MathF.Max(TopMargin, MathF.Min(top, under - height - DeepSpill - Gap));
        }

        return MathF.Floor(top);
    }

    private float Place(TopCard card, float own)
    {
        if (card.Height <= 0f)
        {
            return own;
        }

        float top = MathF.Max(own, _cursor);
        _cursor = top + card.Height + Gap;
        this.Bottom = top + card.Height;
        if (card.Width * 0.5f > _reach)
        {
            _sideBottom = MathF.Max(_sideBottom, top + card.Height);
        }

        return top;
    }
}
