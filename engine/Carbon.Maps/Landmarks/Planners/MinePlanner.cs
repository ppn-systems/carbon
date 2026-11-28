// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks.Planners;

/// <summary>A mine portal with an ore cart, a lantern and spoil heaps of rock.</summary>
internal sealed class MinePlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        const float Px = LandmarkPlanContext.Px;
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.MineEntrance, cx, cy - (8f * Px), 112f * Px, (byte)(c.Hash(1) % 4)));
        float side = c.Hash01(2) < 0.5f ? -1f : 1f;
        float cartX = cx + (side * 78f * Px);
        float cartY = cy + (30f * Px);
        if (c.IsBuildable(cartX, cartY, 40f * Px))
        {
            c.Add(new LandmarkPiece(LandmarkPieceKind.OreCart, cartX, cartY, 1f, (byte)(c.Hash(3) % 3)));
        }

        float lampX = cx - (side * 70f * Px);
        float lampY = cy + (20f * Px);
        if (c.IsBuildable(lampX, lampY, 20f * Px))
        {
            c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, lampX, lampY, 1f, 0));
        }
    }
}
