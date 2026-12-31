// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The current quest of the chain (ADR-107).</summary>
internal sealed class QuestTrackerElement(HudColumn column) : HudElementView
{
    private readonly QuestTrackerWidget _widget = new();

    internal override void Prepare(in HudStep step)
    {
        _widget.Prepare(step.World.Quests, step.World.Items.Rules, step.Fonts!.Ui);
        column.QuestHeight = _widget.Height;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawSkin(spriteBatch, f.Skin, f.World.Quests, f.ViewportWidth,
            column.QuestTrackerTop(f.World.Treasure, f.World.WorldBoss, f.ViewportWidth));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, f.World.Quests, f.ViewportWidth,
            column.QuestTrackerTop(f.World.Treasure, f.World.WorldBoss, f.ViewportWidth));
}
