// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Sidecar;
using Carbon.Economy.Rules;

namespace Carbon.Infrastructure.Configuration;

/// <summary>What only a local singleplayer world has (ADR-064): a launch says it, the file never does.</summary>
public sealed record SingleplayerSettings
{
    /// <summary>Gets the per-launch secret of the local client; empty when none was given. Never printed.</summary>
    public string Secret { get; init; } = string.Empty;

    /// <summary>Gets the game mode the world is set to (ADR-078).</summary>
    public GameMode GameMode
    {
        // A world of one life is Survival and without cheats, whatever the launch asks (ADR-202 D8).
        get => this.Rules.IsOneLife ? GameMode.Survival : field;
        init;
    } = GameMode.Survival;

    /// <summary>Gets a value indicating whether the local player gets the cheats role (ADR-065).</summary>
    public bool AllowCheats
    {
        get => field && this.Rules.AllowsCheats;
        init;
    }

    /// <summary>Gets the file that tells the list of worlds the owner's life ended (ADR-202 D12).</summary>
    public string? EndFile { get; init; }

    /// <summary>Gets what the owner called the world; an open world calls it out (ADR-203 D10).</summary>
    public string WorldName { get; init; } = string.Empty;

    /// <summary>
    /// Gets where the calls of an open world are sent instead of the near networks, as <c>address:port</c>; only this
    /// machine is taken (ADR-203 D10). Tests set it, so that none of them broadcasts.
    /// </summary>
    public string? CallTo { get; init; }

    /// <summary>Gets the rules of the world (ADR-202).</summary>
    public WorldRules Rules { get; init; } = WorldRules.Standard;

    /// <summary>Everything but what is secret.</summary>
    public override string ToString() =>
        $"{nameof(SingleplayerSettings)} {{ GameMode = {this.GameMode}, AllowCheats = {this.AllowCheats}, Rules = {this.Rules} }}";
}
