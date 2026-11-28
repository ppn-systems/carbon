// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>A campfire with tents around it.</summary>
internal sealed class CampPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        const float Px = LandmarkPlanContext.Px;
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Campfire, cx, cy, 1f, 0));
        for (int i = 0; i < 3; i++)
        {
            float a = (-MathF.PI / 2f) + ((i - 1) * 1.1f) + (c.Hash01(i) * 0.3f);
            float x = cx + (LandmarkPlanContext.Cos(a) * 76f * Px);
            float y = cy + (LandmarkPlanContext.Sin(a) * 62f * Px);
            if (c.IsBuildable(x, y, 56f * Px))
            {
                c.Add(new LandmarkPiece(LandmarkPieceKind.Tent, x, y, (56f + (c.Hash01(i + 9) * 10f)) * Px, (byte)(c.Hash(i + 20) % 3)));
            }
        }
    }
}
