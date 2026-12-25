// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Where each top-centre card starts, so no two cover each other: a card keeps its own place and moves down only as far
/// as the cards above it reach. The navigation banner at the right goes under whatever is wide enough to reach it.
/// </summary>
internal sealed class HudTopStack
{
    private const float Gap = 6f;

    internal const float ConnectionTop = 8f;
    internal const float DuelTop = 14f;
    internal const float TargetTop = 14f;
    internal const float InstanceTop = 96f;
    internal const float DefenceTop = 96f;
    internal const float LevelUpTop = 96f;
    internal const float WorldEventTop = 168f;
    internal const float AchievementTop = 240f;

    private float _cursor;
    private float _reach;
    private float _sideBottom;

    public float Connection { get; private set; } = ConnectionTop;

    public float ModSync { get; private set; } = ConnectionTop;

    public float Target { get; private set; } = TargetTop;

    public float Instance { get; private set; } = InstanceTop;

    public float Defence { get; private set; } = DefenceTop;

    public float LevelUp { get; private set; } = LevelUpTop;

    public float WorldEvent { get; private set; } = WorldEventTop;

    public float Achievement { get; private set; } = AchievementTop;

    /// <summary>Gets where the duel's banner starts.</summary>
    public float Duel { get; private set; } = DuelTop;

    /// <summary>Gets the foot of the lowest card (0 when none shows).</summary>
    public float Bottom { get; private set; }

    /// <summary>Gets the highest a card at the side may start, clear of the wide centre cards (0 when none reaches it).</summary>
    public float SideTop => _sideBottom > 0f ? _sideBottom + Gap : 0f;

    /// <summary>Places the cards. <paramref name="sideReach"/> is the half width from which a card reaches the side card.</summary>
    public void Arrange(in TopCards cards, float sideReach)
    {
        _cursor = 0f;
        _sideBottom = 0f;
        this.Bottom = 0f;
        _reach = sideReach;
        _ = this.Place(cards.War, HudColumnLayout.TopMargin);
        this.Duel = this.Place(cards.Duel, DuelTop);
        this.Connection = this.Place(cards.Connection, ConnectionTop);
        this.ModSync = this.Place(cards.ModSync, ConnectionTop);
        this.Target = this.Place(cards.Target, TargetTop);
        this.Instance = this.Place(cards.Instance, InstanceTop);
        this.Defence = this.Place(cards.Defence, DefenceTop);
        this.LevelUp = this.Place(cards.LevelUp, LevelUpTop);
        this.WorldEvent = this.Place(cards.WorldEvent, WorldEventTop);
        this.Achievement = this.Place(cards.Achievement, AchievementTop);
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
