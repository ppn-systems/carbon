// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;

namespace Carbon.Application.World.Commands;

/// <summary>Runs the queued commands of one feature on the tick (ADR-017).</summary>
internal interface IWorldCommandHandler
{
    /// <summary>Gets the kinds of command this handler runs. No kind has two handlers.</summary>
    ReadOnlySpan<WorldCommandKind> Kinds { get; }

    /// <summary>Runs one of its commands. Call while holding the world lock.</summary>
    WorldMutationOutcome Run(in WorldCommand command);
}
