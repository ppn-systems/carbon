// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>Why a client left a mod pack out.</summary>
public enum ModLeftOutReason
{
    /// <summary>The manifest, the archive or a file of the pack is invalid or cannot be read.</summary>
    Broken = 0,

    /// <summary>The archive has no <c>mod.json</c> at its root.</summary>
    NoManifest = 1,

    /// <summary>Another pack has the same id; <see cref="ModLeftOut.Detail"/> is the id.</summary>
    DuplicateId = 2,

    /// <summary>A dependency is missing, disabled or left out; <see cref="ModLeftOut.Detail"/> is its id.</summary>
    MissingDependency = 3,

    /// <summary>The pack is in, or depends on, a dependency cycle; <see cref="ModLeftOut.Detail"/> is a dependency in it.</summary>
    DependencyCycle = 4,

    /// <summary><c>mods.json</c> cannot be read, so every pack uses its own default.</summary>
    UnreadableSettings = 5,
}
