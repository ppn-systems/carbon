// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>A stable's slots held by value, so queuing a status allocates nothing.</summary>
[InlineArray(6)]
public struct PetSlotList
{
    private PetSlotSnapshot _first;
}
