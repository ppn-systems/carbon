// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How one message of a kind is sent.</summary>
internal delegate void OutboundSend<T>(in T message, OutboundBatch batch, WorldSinks sinks);
