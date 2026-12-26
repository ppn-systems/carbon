// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Commands;

/// <summary>
/// A mutating request waiting for the next tick, with the completion its handler awaits. <see cref="Payload"/> carries
/// the lines of a variable-length request (a trader basket); fixed-size requests leave it <see langword="null"/>. An
/// enhancement reads no tile: its <see cref="TileX"/> is a salt for the roll that tests set and no submit does.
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
    TaskCompletionSource<WorldMutationOutcome> Completion,
    object? Payload = null);
