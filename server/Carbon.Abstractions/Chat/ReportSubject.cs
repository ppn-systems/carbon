// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Abstractions.Chat;

/// <summary>A reported player, as chat remembers them.</summary>
/// <param name="ConnectionId">The connection while online, else 0.</param>
/// <param name="CharacterId">The character.</param>
/// <param name="AccountId">The account, or <see cref="Guid.Empty"/> when it is not known.</param>
/// <param name="Name">The character name as written.</param>
/// <param name="Lines">The evidence, oldest first.</param>
public readonly record struct ReportSubject(ulong ConnectionId, Guid CharacterId, Guid AccountId, string Name, IReadOnlyList<ReportedChatLine> Lines);
