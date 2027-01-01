// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Lifecycle;

/// <summary>Every code the host ends with; a number that ends the process stands here and nowhere else.</summary>
public enum ServerExitCode
{
    /// <summary>An orderly stop.</summary>
    Stopped = 0,

    /// <summary>A tick threw, or something else failed at the start or while listening.</summary>
    Faulted = 1,

    /// <summary>The operator wrote something the server does not accept.</summary>
    Refused = 2,

    /// <summary>Another host has the local world open.</summary>
    WorldInUse = 3,

    /// <summary>The database holds another schema version (ADR-119).</summary>
    SchemaMismatch = 4,

    /// <summary>The database holds a world grown from other values (ADR-175 D1).</summary>
    TerrainMismatch = 5,

    /// <summary>The final save failed: rows of the world were lost (ADR-128).</summary>
    SaveFailed = 6,

    /// <summary>A listener's port is taken.</summary>
    PortTaken = 7,
}
