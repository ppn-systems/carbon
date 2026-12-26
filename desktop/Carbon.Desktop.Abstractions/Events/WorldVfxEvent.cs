// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Abstractions.Events;

/// <summary>
/// Transient world-space spritesheet VFX spawn request emitted by client networking/action prediction (ADR-048).
/// </summary>
/// <param name="ClipId">Target clip identifier in <c>resources/vfx/vfx.json</c>.</param>
/// <param name="Position">Initial world-space center coordinates.</param>
/// <param name="Rotation">Orientation in radians.</param>
/// <param name="Scale">Uniform pixel-to-world multiplier (default 1.0).</param>
/// <param name="TintRgba">RGBA tint packed as <c>0xAABBGGRR</c> or <see cref="ColorWhite"/>.</param>
/// <param name="Additive">Optional override for additive blending (<see langword="null"/> uses manifest default).</param>
/// <param name="DelaySeconds">Optional delay before playback starts (for staggered multi-burst ultimates).</param>
/// <param name="FollowEntityId">Optional network/local entity ID to track while playing (<c>0</c> = static world anchor).</param>
/// <param name="FollowLocalPlayer">If <see langword="true"/>, anchors to the local player's interpolated position.</param>
/// <param name="DurationOverrideSeconds">Optional explicit duration (&gt; 0 loops or stretches clip to fit).</param>
/// <param name="Silent">The sheet is drawn and not heard: what it shows is heard from its cause (a skill's cast).</param>
/// <param name="CasterEntityId">The entity the effect belongs to: it goes when that entity is gone or dead (<c>0</c> = nobody's).</param>
public readonly record struct WorldVfxEvent(
    VfxClipId ClipId,
    Vector2 Position,
    float Rotation = 0f,
    float Scale = 1f,
    uint TintRgba = WorldVfxEvent.ColorWhite,
    bool? Additive = null,
    float DelaySeconds = 0f,
    ulong FollowEntityId = 0UL,
    bool FollowLocalPlayer = false,
    float DurationOverrideSeconds = 0f,
    ulong CasterEntityId = 0UL,
    bool Silent = false)
{
    /// <summary>Packed opaque white RGBA tint (<c>255, 255, 255, 255</c>).</summary>
    public const uint ColorWhite = 0xFFFFFFFFu;

    /// <summary>Packs 8-bit RGBA components into an opaque-safe unsigned 32-bit tint.</summary>
    public static uint PackRgba(byte r, byte g, byte b, byte a = 255) =>
        r | ((uint)g << 8) | ((uint)b << 16) | ((uint)a << 24);
}
