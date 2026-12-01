// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// A monster that was killed and then left the client's Area of Interest. It stays visible for a short death collapse
/// instead of vanishing on the frame the server despawns it.
/// </summary>
/// <param name="Entity">Last known render snapshot of the monster, taken just before it was removed.</param>
/// <param name="ElapsedSeconds">Seconds since the monster was recorded as dying.</param>
public readonly record struct DyingMonsterView(RemoteEntityView Entity, float ElapsedSeconds)
{
    /// <summary>Total seconds a dying monster stays visible before it is dropped.</summary>
    public const float DeathDurationSeconds = 0.55f;
}
