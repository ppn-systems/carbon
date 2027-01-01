// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Hosting.Networking.Sinks.Replication;

/// <summary>
/// The head of one observer's delta batch: the tick, the last input of theirs that the tick took, and where they stand.
/// </summary>
internal readonly record struct DeltaHead(ulong ServerTick, uint LastProcessedClientTick, float SelfX, float SelfY);
