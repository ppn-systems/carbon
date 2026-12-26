// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>A tree whose crown is drawn over the figures.</summary>
internal readonly struct CanopyPayload(in MapProp prop, float shakeX)
{
    public readonly MapProp Prop = prop;
    public readonly float ShakeX = shakeX;
}
