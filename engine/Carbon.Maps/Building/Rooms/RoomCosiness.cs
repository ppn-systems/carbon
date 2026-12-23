// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Rooms;

/// <summary>Decoration score of the closed room a tile belongs to; the default value means no closed room.</summary>
/// <param name="Level">0 = none, 1 = warm, 2 = cosy, 3 = luxurious.</param>
/// <param name="HalfPoints">Score in half points, so a repeated piece worth half stays exact.</param>
/// <param name="OwnerId">Owner of the first recorded wall or door around the room; 0 when unknown.</param>
public readonly record struct RoomCosiness(byte Level, int HalfPoints, ulong OwnerId);
