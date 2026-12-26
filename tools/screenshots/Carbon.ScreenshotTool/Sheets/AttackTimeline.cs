// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>How an attack timeline page lays its rows out: the columns it samples and the size of a row.</summary>
internal readonly record struct AttackTimeline(float RowHeight, float RigHeight)
{
    private const float FirstColumnX = 250f;
    private const float ColumnWidth = 146f;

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

    public float FirstRowY => this.RowHeight < 68f ? 86f : 84f;

    public static float ColumnX(int column) => FirstColumnX + (column * ColumnWidth);

    public float FootY(int row) => this.FirstRowY + (row * this.RowHeight) + this.RowHeight - 20f;
}
