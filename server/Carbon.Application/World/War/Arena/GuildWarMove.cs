// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Application.World.War.Arena;

/// <summary>A move between worlds the guild war asks for after its tick (ADR-097).</summary>
/// <param name="MatchId">The war.</param>
/// <param name="CharacterId">Who moves.</param>
/// <param name="ConnectionId">Their connection.</param>
/// <param name="Arena">Battlefield of the war.</param>
/// <param name="Side">Side of the war.</param>
/// <param name="Home">Where and how they were before the war; <see langword="null"/> for a move into it.</param>
internal readonly record struct GuildWarMove(uint MatchId, Guid CharacterId, ulong ConnectionId, int Arena, int Side, CharacterRecord? Home);
