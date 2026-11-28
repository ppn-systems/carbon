// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>Wide open endgame stone arena surrounded by 8 monolith pillars and torches for boss encounters.</summary>
internal sealed class BossArenaPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Altar, cx, cy, 1f, 2));

        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8f);
            float px = cx + (LandmarkPlanContext.Cos(a) * 11.2f);
            float py = cy + (LandmarkPlanContext.Sin(a) * 10.2f);
            c.Add(new LandmarkPiece((i & 1) == 0 ? LandmarkPieceKind.RuinedPillar : LandmarkPieceKind.StoneLantern, px, py, 1f, 1));
        }
    }
}
