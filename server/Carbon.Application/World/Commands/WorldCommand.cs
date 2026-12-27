// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Commands;

/// <summary>
/// A mutating request waiting for the next tick. <see cref="Payload"/> carries
/// the lines of a variable-length request (a trader basket); fixed-size requests leave it <see langword="null"/>.
/// </summary>
internal readonly record struct WorldCommand(
    WorldCommandKind Kind,
    ulong ConnectionId,
    int TileX,
    int TileY,
    StructureKind StructureType,
    StructureRotation Rotation,
    ushort Arg0,
    ushort Arg1,
    int Arg2,
    ushort Arg3,
    object? Payload = null);
