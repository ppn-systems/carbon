// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>
/// Procedural vector emblems for the Social panel (ADR-060): guild banner crest and member rank badges.
/// </summary>
internal static class SocialGlyphs
{
    private static readonly ColorRgba s_crestFill = new(44, 96, 70, 255);
    private static readonly ColorRgba s_crestTrim = new(218, 174, 86, 255);
    internal static readonly ColorRgba LeaderColor = new(250, 204, 21, 255);
    internal static readonly ColorRgba OfficerColor = new(186, 206, 232, 255);

    internal static void DrawGuildCrest(GeometryBatch batch, Vector2 center)
    {
        batch.FillRectangle(new RectangleF(center.X - 9f, center.Y - 10f, 18f, 12f), s_crestFill);
        batch.FillTriangle(new Vector2(center.X - 9f, center.Y + 2f), new Vector2(center.X + 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestFill);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y - 10f), new Vector2(center.X + 9f, center.Y - 10f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y - 10f), new Vector2(center.X - 9f, center.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X + 9f, center.Y - 10f), new Vector2(center.X + 9f, center.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X + 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestTrim, 1.5f);
        batch.FillRectangle(new RectangleF(center.X - 1f, center.Y - 6f, 2f, 10f), s_crestTrim);
        batch.FillRectangle(new RectangleF(center.X - 4f, center.Y - 3f, 8f, 2f), s_crestTrim);
    }

    /// <summary>A crown for the leader, a chevron for officers, nothing for members.</summary>
    internal static void DrawRankMark(GeometryBatch batch, GuildRank rank, Vector2 center)
    {
        if (rank == GuildRank.Leader)
        {
            batch.FillRectangle(new RectangleF(center.X - 5f, center.Y + 1f, 10f, 3f), LeaderColor);
            batch.FillTriangle(new Vector2(center.X - 5f, center.Y + 1f), new Vector2(center.X - 5f, center.Y - 5f), new Vector2(center.X - 1.5f, center.Y + 1f), LeaderColor);
            batch.FillTriangle(new Vector2(center.X - 2.5f, center.Y + 1f), new Vector2(center.X, center.Y - 6f), new Vector2(center.X + 2.5f, center.Y + 1f), LeaderColor);
            batch.FillTriangle(new Vector2(center.X + 1.5f, center.Y + 1f), new Vector2(center.X + 5f, center.Y - 5f), new Vector2(center.X + 5f, center.Y + 1f), LeaderColor);
        }
        else if (rank == GuildRank.Officer)
        {
            batch.DrawLine(new Vector2(center.X - 4f, center.Y - 1f), new Vector2(center.X, center.Y - 5f), OfficerColor, 2f);
            batch.DrawLine(new Vector2(center.X, center.Y - 5f), new Vector2(center.X + 4f, center.Y - 1f), OfficerColor, 2f);
            batch.DrawLine(new Vector2(center.X - 4f, center.Y + 3f), new Vector2(center.X, center.Y - 1f), OfficerColor, 2f);
            batch.DrawLine(new Vector2(center.X, center.Y - 1f), new Vector2(center.X + 4f, center.Y + 3f), OfficerColor, 2f);
        }
    }
}
