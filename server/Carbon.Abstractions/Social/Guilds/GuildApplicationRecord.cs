// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Social;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>A pending join application submitted by a character to a guild (ADR-066).</summary>
/// <param name="GuildId">Target guild id.</param>
/// <param name="CharacterId">Applicant character id.</param>
/// <param name="CharacterName">Applicant character name.</param>
/// <param name="CreatedUtc">UTC timestamp when the application was submitted.</param>
/// <param name="Power">Applicant character power.</param>
/// <param name="ClassId">Applicant class id byte (<c>255</c> when unknown).</param>
public sealed record GuildApplicationRecord(
    Guid GuildId,
    Guid CharacterId,
    string CharacterName,
    DateTimeOffset CreatedUtc,
    ulong Power = CharacterPower.Floor,
    byte ClassId = 255);
