// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks.Planners;

/// <summary>Timber frontier watchtower with supply barrels and lantern.</summary>
internal sealed class WatchtowerPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Watchtower, cx, cy, 2f, (byte)(c.Hash(2) % 2)));
        c.Add(new LandmarkPiece(LandmarkPieceKind.Barrel, cx + 1.8f, cy + 0.4f, 1f, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx - 1.6f, cy + 0.5f, 1f, 0));
    }
}
