// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Live snapshot of client-side server resource-pack download progress (ADR-071).
/// </summary>
public readonly record struct ModAssetSyncProgress(
    bool IsSyncing,
    int CompletedFiles,
    int TotalFiles,
    long DownloadedBytes,
    long TotalBytes,
    string? FaultReason = null)
{
    /// <summary>Idle/no active transfer snapshot.</summary>
    public static ModAssetSyncProgress Idle => default;

    /// <summary>Normalized completion ratio in <c>[0, 1]</c>.</summary>
    public float Fraction
    {
        get
        {
            if (this.TotalBytes > 0)
            {
                return Math.Clamp(this.DownloadedBytes / (float)this.TotalBytes, 0f, 1f);
            }

            if (this.TotalFiles > 0)
            {
                return Math.Clamp(this.CompletedFiles / (float)this.TotalFiles, 0f, 1f);
            }

            return 0f;
        }
    }
}
