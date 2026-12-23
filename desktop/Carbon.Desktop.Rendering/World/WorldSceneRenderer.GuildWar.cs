// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.War;

namespace Carbon.Desktop.Rendering.World;

public sealed partial class WorldSceneRenderer
{
    private const float WarFlagRadiusTiles = Carbon.Combat.War.GuildWarRules.FlagRadiusTiles;

    private static readonly ColorRgba s_warOwn = new(96, 165, 250, 235);
    private static readonly ColorRgba s_warEnemy = new(248, 113, 113, 235);
    private static readonly ColorRgba s_warNeutral = new(203, 213, 225, 235);
    private static readonly ColorRgba s_warPole = new(63, 42, 20, 255);

    /// <summary>Gets or sets the flags of the guild war arena to draw (ADR-097): arena and the holder of each.</summary>
    public (int Arena, GuildWarFlagOwner Centre, GuildWarFlagOwner North, GuildWarFlagOwner South)? WarFlags { get; set; }

    private void DrawWarFlags(float tileSize)
    {
        if (this.WarFlags is not { } flags || (uint)flags.Arena >= WarfieldLayout.ArenaCount)
        {
            return;
        }

        this.DrawWarFlag(flags.Arena, 0, flags.Centre, tileSize);
        this.DrawWarFlag(flags.Arena, 1, flags.North, tileSize);
        this.DrawWarFlag(flags.Arena, 2, flags.South, tileSize);
    }

    // The ring is the ground to hold. The banner's shape says who holds it: square ours, pennant theirs, ring nobody.
    private void DrawWarFlag(int arena, int flag, GuildWarFlagOwner owner, float tileSize)
    {
        (int x, int y) = WarfieldLayout.GetFlagTile(arena, flag);
        Vector2 at = new((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
        ColorRgba color = owner == GuildWarFlagOwner.Own ? s_warOwn : owner == GuildWarFlagOwner.Enemy ? s_warEnemy : s_warNeutral;
        _geometryBatch.DrawCircle(at, WarFlagRadiusTiles * tileSize, color, 72, 3f);
        _geometryBatch.FillRectangle(new RectangleF(at.X - 2f, at.Y - 44f, 4f, 46f), s_warPole);
        switch (owner)
        {
            case GuildWarFlagOwner.Own:
                _geometryBatch.FillRectangle(new RectangleF(at.X + 2f, at.Y - 44f, 22f, 18f), color);
                break;
            case GuildWarFlagOwner.Enemy:
                _geometryBatch.FillTriangle(new Vector2(at.X + 2f, at.Y - 44f), new Vector2(at.X + 28f, at.Y - 34f), new Vector2(at.X + 2f, at.Y - 24f), color);
                break;
            case GuildWarFlagOwner.Neutral:
            default:
                _geometryBatch.DrawCircle(new Vector2(at.X, at.Y - 48f), 8f, color, 20, 3f);
                break;
        }
    }
}
