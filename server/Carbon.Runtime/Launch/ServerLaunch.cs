// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Configuration;
using Carbon.Runtime.Launch.Settings;

namespace Carbon.Runtime.Launch;

/// <summary>What the server runs with, in parts by subject. Read once at the start by the host's <c>LaunchReader</c>.</summary>
public sealed record ServerLaunch
{
    /// <summary>Gets where the world is kept.</summary>
    public required DatabaseSettings Database { get; init; }

    /// <summary>
    /// Gets the world generation seed of the server, which every world without one of its own takes. It is public (clients
    /// mirror the terrain) and never drives a gameplay roll (ADR-026).
    /// </summary>
    public required ulong WorldSeed { get; init; }

    /// <summary>Gets where the server listens.</summary>
    public required ListenerSettings Listeners { get; init; }

    /// <summary>Gets the content folders.</summary>
    public required ContentSettings Content { get; init; }

    /// <summary>Gets what gameplay rolls are keyed with (ADR-026).</summary>
    public required GameplayEntropySettings Entropy { get; init; }

    /// <summary>Gets who may sign in as an owner and how many accounts an address may register.</summary>
    public required AccountSettings Accounts { get; init; }

    /// <summary>Gets the local singleplayer world this server is (ADR-064); <see langword="null"/> on a public server.</summary>
    public SingleplayerSettings? Singleplayer { get; init; }

    /// <summary>Gets the developer's world overrides; empty in Release builds.</summary>
    public WorldDebugOverrides Debug { get; init; } = new();

    /// <summary>
    /// Gets the process whose end stops the server: the desktop client of a singleplayer world, or a tool that started a
    /// server of its own (<c>tools/load-bots</c>).
    /// </summary>
    public int? ParentPid { get; init; }

    /// <summary>Gets a value indicating whether the server ends after it has started once (<c>--verify-boot</c>).</summary>
    public bool VerifyBoot { get; init; }
}
