// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Storage;

/// <summary>The chests found for one player, nearest first, in a list the caller owns.</summary>
internal readonly record struct ChestReach(PlayerState Owner, List<ReachedChest> Chests);
