// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players.Activities;
using Carbon.Items.Containers;

namespace Carbon.Application.World.FastTravel;

/// <summary>A prepared journey about to start, with the scroll that paid for it.</summary>
internal readonly record struct Departure(ulong ConnectionId, Guid CharacterId, JourneyPlan Plan, ItemSlot? Scroll);
