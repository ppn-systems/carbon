// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Application.World.Replication.Messages.Player;

/// <summary>What others see of a cast, queued for them (ADR-153); the recipients are a slice of the tick's.</summary>
internal readonly record struct OutboundAnglerSeen(
    int RecipientsOffset, int RecipientsCount, ulong NetworkId, SeenCast Cast, int TileX, int TileY, ushort ItemId, FishSize Size);
