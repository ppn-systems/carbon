// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>Overgrown monoliths, broken stone pillars, and an ancient altar.</summary>
internal sealed class AncientRuinsPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Altar, cx, cy, 1f, 1));

        for (int i = 0; i < 6; i++)
        {
            float a = (i * (MathF.Tau / 6f)) + (c.Hash01(i) * 0.25f);
            float dist = 4.2f + (c.Hash01(i + 20) * 2.5f);
            float x = cx + (LandmarkPlanContext.Cos(a) * dist);
            float y = cy + (LandmarkPlanContext.Sin(a) * dist * 0.85f);
            if (c.IsBuildable(x, y, 1f))
            {
                c.Add(new LandmarkPiece(LandmarkPieceKind.RuinedPillar, x, y, 1f, (byte)(c.Hash(i + 40) % 3)));
            }
        }

        c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx - 2.2f, cy + 1.5f, 1f, 1));
        c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx + 2.2f, cy + 1.5f, 1f, 1));
    }
}
