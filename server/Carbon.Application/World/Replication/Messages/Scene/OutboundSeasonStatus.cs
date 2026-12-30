// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Application.World.Replication.Messages.Scene;

/// <summary>The running seasonal event, for one player (ADR-109).</summary>
internal readonly record struct OutboundSeasonStatus(ulong ConnectionId, SeasonKind Season, long EndsAtUnixSeconds);
