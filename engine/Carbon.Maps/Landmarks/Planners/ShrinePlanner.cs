// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks.Planners;

/// <summary>An altar behind a shrine gate, flanked by lanterns.</summary>
internal sealed class ShrinePlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        const float Px = LandmarkPlanContext.Px;
        float cx = c.CenterX;
        float cy = c.CenterY;
        c.Add(new LandmarkPiece(LandmarkPieceKind.Altar, cx, cy - (24f * Px), 1f, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.ShrineGate, cx, cy + (c.Radius * 0.62f), 92f * Px, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx - (58f * Px), cy + (18f * Px), 1f, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.StoneLantern, cx + (58f * Px), cy + (18f * Px), 1f, 0));
    }
}
