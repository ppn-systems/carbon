// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>The folders the gameplay content is read from, and whether it is watched.</summary>
public sealed record ContentSettings
{
    /// <summary>Gets the gameplay config folder (ADR-014); empty locates <c>resources/config</c>.</summary>
    public required string ConfigDirectory { get; init; }

    /// <summary>Gets the mod packs folder (ADR-069); empty locates <c>mods</c>.</summary>
    public required string ModsDirectory { get; init; }

    /// <summary>Gets a value indicating whether edits of the config files are taken over while the server runs.</summary>
    public required bool HotReload { get; init; }
}
