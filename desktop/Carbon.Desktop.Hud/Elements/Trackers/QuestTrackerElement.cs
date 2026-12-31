// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The current quest of the chain (ADR-107).</summary>
internal sealed class QuestTrackerElement(HudColumn column, IQuestSession quests, IWorldInventoryView inventory, IWorldTerrainView terrain) : HudElementView
{
    private readonly QuestTrackerWidget _widget = new();

    internal override void Prepare(in HudStep step)
    {
        _widget.Prepare(quests, inventory.Items.Rules, step.Fonts!.Ui);
        column.QuestHeight = _widget.Height;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, quests, f.ViewportWidth,
            column.QuestTrackerTop(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, quests, f.ViewportWidth,
            column.QuestTrackerTop(terrain.Treasure, terrain.WorldBoss, f.ViewportWidth));
}
