// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Actors.Mounts;
using Carbon.App.Rendering.World.Boats;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>What carries a player: a mount or a boat, or neither.</summary>
internal readonly record struct Carriage(MountScene Mounted, BoatScene Boat);
