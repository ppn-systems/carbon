// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Quests;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The current quest of the chain (ADR-107).</summary>
internal sealed class QuestTrackerElement(HudColumn column) : HudElementView
{
    private readonly QuestTrackerWidget _widget = new();

    internal override HudElement Element => HudElement.QuestTracker;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        QuestTrackerWidget.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth, column.QuestTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawGeometry(in HudFrame f) =>
        QuestTrackerWidget.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, column.QuestTrackerTop(f.World, f.ViewportWidth));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Font, f.World, f.ViewportWidth, column.QuestTrackerTop(f.World, f.ViewportWidth));
}
