// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>The World Tree ringed by stone lanterns.</summary>
internal sealed class WorldTreePlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.WorldTree, cx, cy + 1f, 96f * LandmarkPlanContext.Px, (byte)(c.Hash(3) % 4)));
        for (int i = 0; i < 6; i++)
        {
            float a = (i * (MathF.Tau / 6f)) + 0.26f;
            c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx + (LandmarkPlanContext.Cos(a) * 8.5f), cy + 1f + (LandmarkPlanContext.Sin(a) * 7f), 1f, 1));
        }
    }
}
