// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bosses;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Status.Clock;
using Carbon.Desktop.Hud.Status.StatusEffects;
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

    // While invitations wait, their cards take the slot above the minimap and the column moves down.
    public void ApplyInset(float clockExtraHeight)
    {
        HudUiState state = surface.State;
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
        HudColumnLayout.GetStackBottom(viewportWidth, surface.Settings.Display.ShowMinimap, statusStrip.Rows, statusStrip.ColumnInset) + HudColumnLayout.Gap;

    // The boss card sits under a hunt's card.
    public float WorldBossTop(ITreasureSession treasure, int viewportWidth) =>
        this.TreasureTrackerTop(viewportWidth) + (treasure.View.IsShown ? TreasureTrackerWidget.Height + HudColumnLayout.Gap : 0f);

    // The quest card moves down while a hunt's or the boss's card shows above it.
    public float QuestTrackerTop(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth) =>
        this.WorldBossTop(treasure,
            viewportWidth) + (worldBoss.View.IsShown ? WorldBossWidget.HeightOf(worldBoss.View.Phase) + HudColumnLayout.Gap : 0f);

    /// <summary>Gets which pinned recipes and bounty rows end above the hotbar.</summary>
    public HudColumnFit Fit { get; } = new();

    /// <summary>Gets or sets the height of the quest card; 0 while it does not show.</summary>
    public float QuestHeight { get; set; }

    // The pinned recipes start under the quest card.
    public float PinnedTrackerTop(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth) =>
        this.QuestTrackerTop(treasure, worldBoss, viewportWidth) + (this.QuestHeight > 0f ? this.QuestHeight + HudColumnLayout.Gap : 0f);

    /// <summary>Gets the line the column's cards end above: the top of the hotbar's plate, less the gap.</summary>
    internal static float GetColumnFloor(int viewportWidth, int viewportHeight) =>
        HotbarWidget.PlateRect(viewportWidth, viewportHeight).Y - HudColumnLayout.Gap;

    private readonly HudColumnMoreNote _note = new();

    /// <summary>Says how many of the column's cards do not show, on the last one that does; call it after them.</summary>
    public void DrawMore(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth) =>
        _note.Draw(spriteBatch, font, viewportWidth, this.Fit.NoteTop, this.Fit.More);

    /// <summary>Lays out the pinned recipes and the bounty rows for this viewport.</summary>
    public HudColumnFit Arrange(ITreasureSession treasure, IWorldBossSession worldBoss, int viewportWidth, int viewportHeight)
    {
        float cardAbove = this.QuestHeight > 0f ? this.QuestTrackerTop(treasure, worldBoss, viewportWidth)
            : worldBoss.View.IsShown ? this.WorldBossTop(treasure, viewportWidth)
            : this.TreasureTrackerTop(viewportWidth);
        this.Fit.Arrange(this.PinnedTrackerTop(treasure, worldBoss, viewportWidth), GetColumnFloor(viewportWidth, viewportHeight), cardAbove);
        return this.Fit;
    }
}
