// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Gameplay.Trade;

/// <summary>Says whether a replicated entity is a trader NPC (the scene owns the actor catalog lookup).</summary>
/// <param name="entity">Replicated entity.</param>
/// <returns><see langword="true"/> for a trader.</returns>
internal delegate bool TraderFilter(in RemoteEntityView entity);
