// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Construction.Doors;

/// <summary>Snapshot of an alive actor evaluated by <see cref="AutoDoors"/> each fixed tick.</summary>
internal readonly record struct DoorActor(ulong OwnerId, int TileX, int TileY, float WorldX, float WorldY);
