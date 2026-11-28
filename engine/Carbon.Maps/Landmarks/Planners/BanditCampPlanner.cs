// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>Outlaw bandit camp featuring a watchtower, central bonfire, tents, and stolen barrels.</summary>
internal sealed class BanditCampPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        const float Px = LandmarkPlanContext.Px;
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Campfire, cx, cy, 1f, 0));

        float towerX = cx - 4.0f;
        float towerY = cy - 2.5f;
        if (c.IsBuildable(towerX, towerY, 2f))
        {
            c.Add(new LandmarkPiece(LandmarkPieceKind.Watchtower, towerX, towerY, 2f, 0));
        }

        for (int i = 0; i < 4; i++)
        {
            float a = (i * (MathF.Tau / 4f)) + 0.4f + (c.Hash01(i + 10) * 0.2f);
            float x = cx + (LandmarkPlanContext.Cos(a) * 3.8f);
            float y = cy + (LandmarkPlanContext.Sin(a) * 3.2f);
            if (c.IsBuildable(x, y, 56f * Px) && !c.Overlaps(x, y, 1.8f))
            {
                c.Add(new LandmarkPiece(LandmarkPieceKind.Tent, x, y, 58f * Px, (byte)(c.Hash(i + 50) % 3)));
            }
        }

        c.Add(new LandmarkPiece(LandmarkPieceKind.Barrel, cx + 2.0f, cy + 1.4f, 1f, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.Barrel, cx + 2.9f, cy + 1.1f, 1f, 1));
    }
}
