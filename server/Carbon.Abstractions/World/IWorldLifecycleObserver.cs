// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Abstractions.World;

/// <summary>
/// Application-layer port receiving domain world lifecycle events outside the authoritative world lock (ADR-069).
/// </summary>
public interface IWorldLifecycleObserver
{
    /// <summary>Handles one domain world lifecycle event.</summary>
    void OnWorldEvent(in WorldLifecycleEvent worldEvent);
}
