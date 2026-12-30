// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Treasure.Rewards;

/// <summary>A won treasure waiting for its hunt row to be deleted before it drops (ADR-088: pays once).</summary>
internal sealed record TreasurePayment(Guid CharacterId, ulong NetworkId, byte Tier, int TileX, int TileY);
