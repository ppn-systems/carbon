// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Runtime.Launch.Settings;

/// <summary>
/// The shares of the time a stop takes, in their order (ADR-175 D3). The compose file's <c>stop_grace_period</c> is more
/// than <see cref="Longest"/>, and a local world is waited for at least <see cref="WithoutNotice"/>; a test holds each.
/// </summary>
internal static class ShutdownTimeouts
{
    /// <summary>The most a SIGTERM may warn the players before the stop begins.</summary>
    public const int LongestNoticeSeconds = 15;

    /// <summary>The last save, the wait for a periodic flush still running included (ADR-128 D4).</summary>
    public static readonly TimeSpan LastSave = TimeSpan.FromSeconds(15);

    /// <summary>The friend and guild saves still queued.</summary>
    public static readonly TimeSpan SocialSaves = TimeSpan.FromSeconds(10);

    /// <summary>World generation still running in the background.</summary>
    public static readonly TimeSpan Builds = TimeSpan.FromSeconds(5);

    /// <summary>A database backup that still runs (ADR-175 D4).</summary>
    public static readonly TimeSpan Backup = TimeSpan.FromSeconds(10);

    /// <summary>Gets the time of a stop without a notice.</summary>
    public static TimeSpan WithoutNotice => LastSave + SocialSaves + Builds + Backup;

    /// <summary>Gets the time of a stop after the longest notice.</summary>
    public static TimeSpan Longest => WithoutNotice + TimeSpan.FromSeconds(LongestNoticeSeconds);
}
