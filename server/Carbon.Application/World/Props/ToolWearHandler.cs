// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Props;

/// <summary>Wears the player's active tool by <paramref name="loss"/>; returns whether the slot changed.</summary>
internal delegate bool ToolWearHandler(PlayerState state, in ItemSlot activeSlot, float loss, out ItemSlot updatedSlot);
