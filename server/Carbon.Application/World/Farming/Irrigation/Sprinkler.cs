// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Farming.Irrigation;

/// <summary>A sprinkler or its blueprint; a radius of 0 waters nothing.</summary>
internal readonly record struct Sprinkler(ulong OwnerId, int Radius);
