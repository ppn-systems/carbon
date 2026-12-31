// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>The memory of one figure, one part to a duty.</summary>
internal struct FigureRecord
{
    public CompiledVectorRig? Rig;
    public ClipFade Fade;
    public Stride Stride;
    public BodySprings Springs;
    public Turning Turning;
    public BodyWeight Weight;
    public Waiting Waiting;
    public Mood Mood;
    public HitReaction Hit;
    public float LastSeen;
}
