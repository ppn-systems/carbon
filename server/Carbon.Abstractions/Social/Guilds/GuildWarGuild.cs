// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>A guild as the guild war names it (ADR-097).</summary>
public readonly record struct GuildWarGuild(Guid GuildId, string Name, string Tag);
