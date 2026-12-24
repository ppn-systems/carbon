// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Bosses;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The scheduled world boss (ADR-102); the state lives in <see cref="Bosses.WorldBossSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public WorldBossView WorldBoss => _worldBoss.View;
}
