// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>A standing prop of the frame, how it shows a blow and whether it is a shrine that sleeps.</summary>
internal readonly struct PropPayload(in MapProp prop, Vector2 shakeOffset, float hitFlash, float scaleY, float shine, bool asleep)
{
    public readonly MapProp Prop = prop;
    public readonly Vector2 ShakeOffset = shakeOffset;
    public readonly float HitFlash = hitFlash;
    public readonly float ScaleY = scaleY;
    public readonly float Shine = shine;
    public readonly bool Asleep = asleep;
}
