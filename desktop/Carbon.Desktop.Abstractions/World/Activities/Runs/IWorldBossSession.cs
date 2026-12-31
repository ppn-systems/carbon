// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>The world boss as the whole server hears about it (ADR-083).</summary>
public interface IWorldBossSession
{
    /// <summary>Gets the boss as the server last described it.</summary>
    WorldBossView View { get; }
}
