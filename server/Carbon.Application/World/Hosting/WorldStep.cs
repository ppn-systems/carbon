// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>One named step of a tick. The name says where it stands in <see cref="WorldTickOrder"/>.</summary>
internal readonly record struct WorldStep(string Name, WorldStepAction Run);
