// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social.Parties;

/// <summary>One member of a party.</summary>
/// <param name="CharacterId">The character.</param>
/// <param name="ConnectionId">Its connection, or 0 while it is disconnected and its seat is held.</param>
public readonly record struct PartyMemberRef(Guid CharacterId, ulong ConnectionId);
