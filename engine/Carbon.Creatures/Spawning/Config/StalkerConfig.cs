// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// The <c>underworld.stalker</c> block of <c>spawning.json</c> (ADR-231): the one creature that follows a player who is
/// alone and far from the way up.
/// </summary>
public sealed record StalkerConfig
{
    /// <summary>Gets the monster id of the creature; empty when nothing follows anybody.</summary>
    [JsonInclude]
    public string MonsterId { get; internal set; } = string.Empty;

    /// <summary>Gets the status effect that makes the carried light sink.</summary>
    [JsonInclude]
    public string SinkingEffect { get; internal set; } = "sinking_light";

    /// <summary>Gets how far from the nearest ascent, in tiles, a player is far out.</summary>
    [JsonInclude]
    public int FarTiles { get; internal set; } = 60;

    /// <summary>Gets how long a player is alone and far out before something comes.</summary>
    [JsonInclude]
    public float FarSeconds { get; internal set; } = 180f;

    /// <summary>Gets within how many tiles another player is company.</summary>
    [JsonInclude]
    public int CompanyTiles { get; internal set; } = 24;

    /// <summary>Gets the least time it follows before it does anything.</summary>
    [JsonInclude]
    public float FollowMinSeconds { get; internal set; } = 30f;

    /// <summary>Gets the most time it follows before it does anything.</summary>
    [JsonInclude]
    public float FollowMaxSeconds { get; internal set; } = 120f;

    /// <summary>Gets in what share of cases it goes away without a blow.</summary>
    [JsonInclude]
    public float LeaveShare { get; internal set; } = 0.5f;

    /// <summary>Gets the least pause, in minutes, before a player is followed again.</summary>
    [JsonInclude]
    public float PauseMinMinutes { get; internal set; } = 8f;

    /// <summary>Gets the most pause, in minutes, before a player is followed again.</summary>
    [JsonInclude]
    public float PauseMaxMinutes { get; internal set; } = 16f;

    /// <summary>Gets how long, in minutes, a player is left alone after it fled from them.</summary>
    [JsonInclude]
    public float FledPauseMinutes { get; internal set; } = 30f;

    /// <summary>Gets how long the carried light sinks.</summary>
    [JsonInclude]
    public float SinkSeconds { get; internal set; } = 4f;

    /// <summary>Gets from how many tiles it leaps at most.</summary>
    [JsonInclude]
    public float LeapTiles { get; internal set; } = 6f;

    /// <summary>Gets the share of the target's full health the leap is aimed to take, before what protects them.</summary>
    [JsonInclude]
    public float LeapHealthShare { get; internal set; } = 0.25f;

    /// <summary>Gets the share of its health at which it flees.</summary>
    [JsonInclude]
    public float FleeHealthShare { get; internal set; } = 0.34f;

    /// <summary>Gets within how many tiles lava lights the ground.</summary>
    [JsonInclude]
    public int LavaLightTiles { get; internal set; } = 3;

    /// <summary>Gets how many tiles outside the carried light it keeps.</summary>
    [JsonInclude]
    public float EdgeMarginTiles { get; internal set; } = 1f;

    /// <summary>Gets how far, in tiles, it keeps from one who carries no light.</summary>
    [JsonInclude]
    public float DarkKeepTiles { get; internal set; } = 5f;

    /// <summary>Gets how near, in tiles, it comes while the carried light sinks.</summary>
    [JsonInclude]
    public float SinkKeepTiles { get; internal set; } = 4f;

    /// <summary>Gets how far from its target, in tiles, it is born; out of sight of everybody.</summary>
    [JsonInclude]
    public int BornTiles { get; internal set; } = 20;

    /// <summary>Gets how long it stays after it lost sight of its target before it gives up.</summary>
    [JsonInclude]
    public float GiveUpSeconds { get; internal set; } = 8f;
}
