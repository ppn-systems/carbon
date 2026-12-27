// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>How an attack timeline page lays its rows out: the columns it samples and the size of a row.</summary>
internal static class AttackTimeline
{
    private const float FirstColumnX = 250f;
    private const float ColumnWidth = 146f;

    public const float RowHeight = 116f;
    public const float RigHeight = 58f;
    public const float FirstRowY = 80f;
    public const int RowsPerPage = 5;

    /// <summary>The (phase, progress) samples rendered left to right in each row.</summary>
    public static readonly (AttackPhase Phase, float Progress, string Label)[] Samples =
    [
        (AttackPhase.Windup, 0.05f, "WINDUP 0%"),
        (AttackPhase.Windup, 0.6f, "WINDUP 60%"),
        (AttackPhase.Windup, 1f, "WINDUP END"),
        (AttackPhase.Travel, 0.5f, "TRAVEL 50%"),
        (AttackPhase.Active, 0.1f, "ACTIVE"),
        (AttackPhase.Active, 0.9f, "ACTIVE END"),
        (AttackPhase.Recovery, 0.4f, "RECOVERY"),
    ];

    public static float ColumnX(int column) => FirstColumnX + (column * ColumnWidth);

    public static float FootY(int row) => FirstRowY + (row * RowHeight) + 66f;
}
