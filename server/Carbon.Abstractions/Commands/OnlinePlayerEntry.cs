// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Read-only snapshot entry of an online player in the chat roster (ADR-065).
/// </summary>
public readonly record struct OnlinePlayerEntry(ulong ConnectionId, Guid CharacterId, string Name);
