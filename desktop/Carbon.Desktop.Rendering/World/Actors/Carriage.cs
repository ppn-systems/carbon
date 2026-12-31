// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Boats;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>What carries a player: a mount or a boat, or neither.</summary>
internal readonly record struct Carriage(MountScene Mounted, BoatScene Boat);
