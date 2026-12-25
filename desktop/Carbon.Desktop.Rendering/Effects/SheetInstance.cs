// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>One sheet effect in play, a slot of <see cref="SpriteVfxLayer"/>.</summary>
internal struct SheetInstance
{
    /// <summary>A badge's place beside its figure (<see cref="VfxBadges.Offset"/>).</summary>
    public int Slot;

    public ulong Sequence;
    public VfxClipId ClipId;
    public Vector2 Position;
    public float Rotation;
    public float Scale;
    public ColorRgba Color;
    public bool Additive;
    public float DelayRemaining;
    public float Elapsed;
    public float Duration;
    public ulong FollowEntityId;
    public ulong CasterEntityId;
    public bool FollowLocalPlayer;
}
