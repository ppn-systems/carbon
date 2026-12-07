// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Identity;

/// <summary>
/// Configures loopback-only singleplayer authentication on an integrated local host (ADR-064).
/// </summary>
/// <param name="Enabled">Whether singleplayer authentication isolation is active.</param>
/// <param name="Secret">Ephemeral per-launch secret required when <paramref name="Enabled"/> is <see langword="true"/>.</param>
/// <param name="LocalUsername">Auto-provisioned local account username.</param>
/// <param name="AllowCheats">Whether singleplayer cheats (Owner commands) are enabled for this session (ADR-065).</param>
public sealed record SingleplayerAuthOptions(
    bool Enabled,
    string? Secret,
    string LocalUsername = "local",
    bool AllowCheats = false)
{
    /// <summary>Standard multiplayer configuration where public registration, passwords, and remember tokens apply.</summary>
    public static SingleplayerAuthOptions Disabled { get; } = new(false, null);
}
