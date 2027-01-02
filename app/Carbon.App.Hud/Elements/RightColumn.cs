// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Bosses;
using Carbon.App.Hud.Activities.Treasure;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Minimap;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Hud.Status.Clock;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements;

/// <summary>
/// The stack of the right-hand column (<see cref="RightColumnLayout"/>): the notices above the minimap push it down (ADR-059,
/// ADR-084), and each card starts under the ones that show above it.
/// </summary>
internal sealed class RightColumn(HudSurface surface, MinimapRadarWidget minimap, WorldMapModalWidget worldMap, DayNightClockWidget clock, StatusEffectStripWidget statusStrip)
{
    /// <summary>Gets how far the notices above the minimap push the column down.</summary>
    public float Inset => minimap.ColumnInset;

    public float ClockInset => clock.ColumnInset;

    /// <summary>Gets how far everything under the clock is pushed down: <see cref="Inset"/> and the clock's night line.</summary>
    public float StripInset => statusStrip.ColumnInset;

    /// <summary>Gets how many rows the status strip takes.</summary>
    public int StatusRows => statusStrip.Rows;

    // While invitations wait, their cards take the slot above the minimap and the column moves down.
    public void ApplyInset(float clockExtraHeight)
    {
        HudState state = surface.State;
        float inset = state.Invitations.ColumnInset;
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
        RightColumnLayout.GetStackBottom(viewportWidth, surface.Settings.Display.ShowMinimap, statusStrip.Rows, statusStrip.ColumnInset) + RightColumnLayout.Gap;

    // The boss card sits under a hunt's card.
    public float WorldBossTop(ITreasureSession treasure, int viewportWidth) =>
        this.TreasureTrackerTop(viewportWidth) + (treasure.View.IsShown ? TreasureTrackerWidget.Height + RightColumnLayout.Gap : 0f);

    // The quest card moves down while a hunt's or the boss's card shows above it.
    public float QuestTrackerTop(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth) =>
        this.WorldBossTop(treasure,
            viewportWidth) + (worldBoss.View.IsShown ? WorldBossWidget.HeightOf(worldBoss.View.Phase) + RightColumnLayout.Gap : 0f);

    /// <summary>Gets which pinned recipes and bounty rows end above the hotbar.</summary>
    public RightColumnFit Fit { get; } = new();

    /// <summary>Gets or sets the height of the quest card; 0 while it does not show.</summary>
    public float QuestHeight { get; set; }

    // The pinned recipes start under the quest card.
    public float PinnedTrackerTop(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth) =>
        this.QuestTrackerTop(treasure, worldBoss, viewportWidth) + (this.QuestHeight > 0f ? this.QuestHeight + RightColumnLayout.Gap : 0f);

    /// <summary>Gets the line the column's cards end above: the top of the hotbar's plate, less the gap.</summary>
    internal static float GetColumnFloor(int viewportWidth, int viewportHeight) =>
        HotbarWidget.PlateRect(viewportWidth, viewportHeight).Y - RightColumnLayout.Gap;

    private readonly RightColumnMoreNote _note = new();

    /// <summary>Says how many of the column's cards do not show, on the last one that does; call it after them.</summary>
    public void DrawMore(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth) =>
        _note.Draw(spriteBatch, font, viewportWidth, this.Fit.NoteTop, this.Fit.More);

    /// <summary>Lays out the pinned recipes and the bounty rows for this viewport.</summary>
    public RightColumnFit Arrange(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth, int viewportHeight)
    {
        float cardAbove = this.QuestHeight > 0f ? this.QuestTrackerTop(treasure, worldBoss, viewportWidth)
            : worldBoss.View.IsShown ? this.WorldBossTop(treasure, viewportWidth)
            : this.TreasureTrackerTop(viewportWidth);
        this.Fit.Arrange(this.PinnedTrackerTop(treasure, worldBoss, viewportWidth), GetColumnFloor(viewportWidth, viewportHeight), cardAbove);
        return this.Fit;
    }
}
