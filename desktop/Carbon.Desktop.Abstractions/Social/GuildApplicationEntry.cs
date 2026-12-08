// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One pending guild join application visible to guild officers and the leader (ADR-066).</summary>
/// <param name="Name">Applicant character name.</param>
/// <param name="Level">Applicant character level.</param>
/// <param name="ClassId">Applicant class id byte (<c>255</c> when unknown).</param>
/// <param name="Online">Whether the applicant is currently online.</param>
/// <param name="AppliedUnixSeconds">Unix timestamp in seconds when applied.</param>
public readonly record struct GuildApplicationEntry(
    string Name,
    ushort Level,
    byte ClassId,
    bool Online,
    long AppliedUnixSeconds);
