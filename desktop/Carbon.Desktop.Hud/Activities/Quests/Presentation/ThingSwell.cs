// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Stage;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>Reward cells that swell one after the other from <paramref name="Start"/>.</summary>
internal readonly record struct ThingSwell(float Start, ThingStageStyle Style)
{
    private const float Lead = 0.2f;
    private const float Apart = 0.16f;
    private const float Length = 0.5f;
    private const float From = 1.3f;

    /// <summary>Gets the share of its size the icon of cell <paramref name="index"/> is drawn at.</summary>
    public float ScaleOf(int index, float time)
    {
        ThingStageStyle style = this.Style;
        return StageMoment.At(this.Start + Lead + (index * Apart), Length, time, in style, From).Scale;
    }
}
