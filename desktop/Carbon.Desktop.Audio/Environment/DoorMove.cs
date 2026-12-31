// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>A door that opened or shut since the last look.</summary>
/// <param name="Position">Middle of the door's tile in world pixels.</param>
/// <param name="Opened">Whether it is open now.</param>
public readonly record struct DoorMove(Vector2 Position, bool Opened);
