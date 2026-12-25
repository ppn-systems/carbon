// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Actors;

/// <summary>The settlement a post belongs to: its centre tile, which posts are measured from and keys are made of, and its style.</summary>
internal readonly record struct SettlementOrigin(int TileX, int TileY, byte Style);
