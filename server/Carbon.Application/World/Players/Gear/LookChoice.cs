// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Contracts.Identity.Characters;
using Carbon.Progression.Races;

namespace Carbon.Application.World.Players.Gear;

/// <summary>The look a player asked for on the way in: taken when the races of the server allow it.</summary>
internal sealed class LookChoice(WorldTables tables, TimeProvider time)
{
    /// <summary>Puts <paramref name="look"/> on the record when it is a change the server allows.</summary>
    public bool TryApply(ref CharacterRecord record, CharacterLook? look)
    {
        if (look is not { } wanted || record.Look.Equals(wanted) || tables.Races.Check(in wanted) != CharacterLookStatus.Valid)
        {
            return false;
        }

        record = record with { Look = wanted, UpdatedAtUtc = time.GetUtcNow() };
        return true;
    }
}
