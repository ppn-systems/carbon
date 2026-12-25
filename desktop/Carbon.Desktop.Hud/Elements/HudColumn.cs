// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Clock;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// The stack of the right-hand column (<see cref="HudColumnLayout"/>): the notices above the minimap push it down (ADR-059,
/// ADR-084), and each card starts under the ones that show above it.
/// </summary>
internal sealed class HudColumn(HudSurface surface, MinimapRadarWidget minimap, WorldMapModalWidget worldMap, DayNightClockWidget clock, StatusEffectStripWidget statusStrip)
{
    /// <summary>Gets how far the notices above the minimap push the column down.</summary>
    public float Inset => minimap.ColumnInset;

    public float ClockInset => clock.ColumnInset;

    /// <summary>Gets how far everything under the clock is pushed down: <see cref="Inset"/> and the clock's night line.</summary>
    public float StripInset => statusStrip.ColumnInset;

    /// <summary>Gets how many rows the status strip takes.</summary>
    public int StatusRows => statusStrip.Rows;

    // The duel notice sits under the trade request when both show.
    public float DuelNoticeTop => surface.State.TradeInvite is not null ? PlayerTradeInviteWidget.ColumnInset : 0f;

    // ADR-059: while a trade request shows, its notice takes the slot above the minimap and the column moves down.
    public void ApplyInset(float clockExtraHeight)
    {
        HudUiState state = surface.State;
        float inset = this.DuelNoticeTop + (state.Duel is not null ? DuelWidget.ColumnInset : 0f);
        minimap.ColumnInset = inset;
        minimap.Party = state.Party;
        worldMap.Party = state.Party;
        minimap.Pings = state.Pings;
        worldMap.Pings = state.Pings;
        clock.ColumnInset = inset;
        statusStrip.ColumnInset = inset + clockExtraHeight;
    }

    /// <summary>Gets where the treasure tracker starts: at the foot of the column.</summary>
    public float TreasureTrackerTop(int viewportWidth) =>
        HudColumnLayout.GetStackBottom(viewportWidth, surface.Settings.ShowMinimap, statusStrip.Rows, statusStrip.ColumnInset) + HudColumnLayout.Gap;

    // The boss card sits under a hunt's card.
    public float WorldBossTop(IWorldReadModel world, int viewportWidth) =>
        this.TreasureTrackerTop(viewportWidth) + (world.Treasure.View.IsShown ? TreasureTrackerWidget.Height + HudColumnLayout.Gap : 0f);

    // The quest card moves down while a hunt's or the boss's card shows above it.
    public float QuestTrackerTop(IWorldReadModel world, int viewportWidth) =>
        this.WorldBossTop(world, viewportWidth) + (world.WorldBoss.View.IsShown ? WorldBossWidget.Height + HudColumnLayout.Gap : 0f);

    /// <summary>Gets which pinned recipes and bounty rows end above the hotbar.</summary>
    public HudColumnFit Fit { get; } = new();

    /// <summary>Gets or sets the height of the quest card; 0 while it does not show.</summary>
    public float QuestHeight { get; set; }

    // The pinned recipes start under the quest card.
    public float PinnedTrackerTop(IWorldReadModel world, int viewportWidth) =>
        this.QuestTrackerTop(world, viewportWidth) + (this.QuestHeight > 0f ? this.QuestHeight + HudColumnLayout.Gap : 0f);

    private readonly HudColumnMoreNote _note = new();

    /// <summary>Says how many of the column's cards do not show, on the last one that does; call it after them.</summary>
    public void DrawMore(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth) =>
        _note.Draw(spriteBatch, font, viewportWidth, this.Fit.NoteTop, this.Fit.More);

    /// <summary>Lays out the pinned recipes and the bounty rows for this viewport.</summary>
    public HudColumnFit Arrange(IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        float cardAbove = this.QuestHeight > 0f ? this.QuestTrackerTop(world, viewportWidth)
            : world.WorldBoss.View.IsShown ? this.WorldBossTop(world, viewportWidth)
            : this.TreasureTrackerTop(viewportWidth);
        this.Fit.SetBounties(BountyTrackerWidget.Rows(world), world.AuthoritativeTimeHour is not null);
        this.Fit.Arrange(this.PinnedTrackerTop(world, viewportWidth), HudColumnLayout.GetColumnFloor(viewportWidth, viewportHeight), cardAbove);
        return this.Fit;
    }
}
