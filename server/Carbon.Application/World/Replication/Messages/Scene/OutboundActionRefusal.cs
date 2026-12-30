// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Application.World.Replication.Messages.Scene;

/// <summary>A refusal of something no request is waiting on, told to the player who tried it.</summary>
internal readonly record struct OutboundActionRefusal(ulong ConnectionId, ushort RequestOpCode, OpStatus Status);
