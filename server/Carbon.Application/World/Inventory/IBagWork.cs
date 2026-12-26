// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Inventory;

/// <summary>One work a living player does with their bag. <see cref="BagWorkRunner"/> runs it under the world lock.</summary>
internal interface IBagWork<TResult>
    where TResult : struct
{
    /// <summary>Refuses what is wrong before anyone is looked for.</summary>
    OpStatus CheckLocked(in WorldCommand command) => OpStatus.Ok;

    /// <summary>Does the work, or refuses it and changes nothing.</summary>
    WorkDone<TResult> DoLocked(PlayerState state, Vector2 position, in WorldCommand command);

    /// <summary>Tells what belongs to this work after the bag was marked and before its slots are told.</summary>
    void MarkedLocked(PlayerState state, in WorldCommand command, in TResult result)
    {
    }

    /// <summary>Tells what belongs to this work after all else was told.</summary>
    void ToldLocked(PlayerState state, in WorldCommand command, in TResult result)
    {
    }
}
