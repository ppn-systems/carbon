// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>How a player rests, queued for those to tell (ADR-206); the recipients are a slice of the tick's.</summary>
internal readonly record struct OutboundRest(
    int RecipientsOffset, int RecipientsCount, ulong NetworkId, RestMode Mode, int BedTileX, int BedTileY);
