// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>What a figure is doing: its clip, the clip's time and how hurt it looks.</summary>
internal readonly record struct HeroPose(string Clip, float Time, float Hurt)
{
    public static HeroPose Idle => new("idle", 0f, 0f);
}
