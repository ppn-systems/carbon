// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Application.World.FastTravel;

/// <summary>A recall scroll used on the tick, whose journey starts after it.</summary>
/// <param name="ConnectionId">Who travels.</param>
/// <param name="CharacterId">Whose scroll it is.</param>
/// <param name="Scroll">The one scroll taken from the bag, given back when the journey is refused.</param>
internal readonly record struct PendingRecall(ulong ConnectionId, Guid CharacterId, ItemSlot Scroll);
