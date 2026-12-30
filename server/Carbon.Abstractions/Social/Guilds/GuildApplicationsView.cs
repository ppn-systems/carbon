// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>Pending guild join applications projected for officers and the leader (ADR-066).</summary>
/// <param name="Applicants">The applications.</param>
public sealed record GuildApplicationsView(GuildApplicantWire[] Applicants);
