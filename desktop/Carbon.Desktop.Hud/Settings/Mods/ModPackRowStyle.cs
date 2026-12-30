// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>The measures of a pack's row: the full-screen picker and the settings window draw it at two sizes.</summary>
internal readonly record struct ModPackRowStyle
{
    public required float Height { get; init; }

    public required float Left { get; init; }

    public required float Top { get; init; }

    public required float WidthTrim { get; init; }

    public required float EmblemInset { get; init; }

    public required float EmblemSize { get; init; }

    public required float TextGap { get; init; }

    public required float EdgeInset { get; init; }

    public required float LockedEdgeInset { get; init; }

    public required float MinTextWidth { get; init; }

    public required float NameY { get; init; }

    public required float NameScale { get; init; }

    public required float VersionY { get; init; }

    public required float VersionScale { get; init; }

    public required float VersionGap { get; init; }

    public required float VersionRoom { get; init; }

    public required float DescriptionY { get; init; }

    public required float DescriptionScale { get; init; }

    public required float DescriptionGap { get; init; }

    public required float PillBottom { get; init; }

    public required float PillHeight { get; init; }

    public required float PillPad { get; init; }

    public required float PillGap { get; init; }

    public required float PillScale { get; init; }

    public required float PillSpan { get; init; }

    public required float LockedPillPad { get; init; }

    public required float LockRight { get; init; }

    public required float LockY { get; init; }

    public required float LockSize { get; init; }

    /// <summary>Gets the row of the full-screen Mods screen.</summary>
    public static ModPackRowStyle Screen { get; } = new()
    {
        Height = 80f,
        Left = 8f,
        Top = 7f,
        WidthTrim = 24f,
        EmblemInset = 10f,
        EmblemSize = 56f,
        TextGap = 24f,
        EdgeInset = 14f,
        LockedEdgeInset = 34f,
        MinTextWidth = 60f,
        NameY = 12f,
        NameScale = 0.96f,
        VersionY = 14f,
        VersionScale = 0.82f,
        VersionGap = 8f,
        VersionRoom = 10f,
        DescriptionY = 40f,
        DescriptionScale = 0.84f,
        DescriptionGap = 8f,
        PillBottom = 27f,
        PillHeight = 18f,
        PillPad = 12f,
        PillGap = 6f,
        PillScale = 0.78f,
        PillSpan = 18f,
        LockedPillPad = 14f,
        LockRight = 28f,
        LockY = 12f,
        LockSize = 14f,
    };

    /// <summary>Gets the row of the Mods page of the settings window.</summary>
    public static ModPackRowStyle Window { get; } = new()
    {
        Height = 62f,
        Left = 7f,
        Top = 6f,
        WidthTrim = 22f,
        EmblemInset = 8f,
        EmblemSize = 44f,
        TextGap = 18f,
        EdgeInset = 10f,
        LockedEdgeInset = 28f,
        MinTextWidth = 48f,
        NameY = 9f,
        NameScale = 0.88f,
        VersionY = 11f,
        VersionScale = 0.76f,
        VersionGap = 6f,
        VersionRoom = 8f,
        DescriptionY = 34f,
        DescriptionScale = 0.76f,
        DescriptionGap = 6f,
        PillBottom = 22f,
        PillHeight = 15f,
        PillPad = 10f,
        PillGap = 4f,
        PillScale = UiMetrics.CaptionScale,
        PillSpan = 14f,
        LockedPillPad = 10f,
        LockRight = 22f,
        LockY = 9f,
        LockSize = 12f,
    };
}
