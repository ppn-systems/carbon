// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World.Admin;

/// <summary>One part of what an operator does. It names the kinds it runs; <see cref="AdminActionTable"/> finds it by them.</summary>
internal interface IAdminAct
{
    /// <summary>Gets the kinds of admin action this part runs. No kind has two parts.</summary>
    ReadOnlySpan<WorldAdminActionKind> Kinds { get; }

    /// <summary>Runs one of its actions. Call under the world lock.</summary>
    WorldAdminOutcome RunLocked(WorldAdminRequest request);
}
