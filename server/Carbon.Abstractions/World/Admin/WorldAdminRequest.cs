// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;

namespace Carbon.Abstractions.World.Admin;

/// <summary>
/// Request payload for a tick-queued administrative world mutation or query (ADR-065).
/// </summary>
public sealed record WorldAdminRequest(
    WorldAdminActionKind Kind,
    ulong ActorConnectionId,
    ulong TargetConnectionId = 0UL,
    string StringArg0 = "",
    string StringArg1 = "",
    float FloatArg0 = 0f,
    float FloatArg1 = 0f,
    long IntArg0 = 0L,
    long IntArg1 = 0L,
    bool BoolArg = false,
    WeatherKind Weather = WeatherKind.Clear);
