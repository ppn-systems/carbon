// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Players;

namespace Carbon.Application.World;

/// <summary>Where a connection plays, as far as its survival requests go.</summary>
internal readonly record struct SurvivalPlace(IWorldSurvivalService Requests, string WorldId, bool IsDungeon);
