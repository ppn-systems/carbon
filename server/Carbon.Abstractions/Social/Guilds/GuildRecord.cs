// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Social.Guilds;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>A saved guild and its members (ADR-060, ADR-066).</summary>
/// <param name="GuildId">Guild id.</param>
/// <param name="Name">Guild name (unique, case-insensitive).</param>
/// <param name="Tag">Guild tag (unique, upper case ASCII).</param>
/// <param name="CreatedUtc">When the guild was founded.</param>
/// <param name="Members">Members with their ranks.</param>
/// <param name="Notice">Optional guild notice / MOTD text.</param>
/// <param name="Renown">Renown from guild wars (ADR-097); written only by the war store.</param>
public sealed record GuildRecord(
    Guid GuildId,
    string Name,
    string Tag,
    DateTimeOffset CreatedUtc,
    IReadOnlyList<GuildMember> Members,
    string Notice = "",
    int Renown = 0);
