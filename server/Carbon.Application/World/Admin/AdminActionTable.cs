// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>Which part runs which admin action. Every kind of <see cref="WorldAdminActionKind"/> has exactly one.</summary>
internal sealed class AdminActionTable
{
    private readonly IAdminAct?[] _acts = new IAdminAct?[byte.MaxValue + 1];

    /// <summary>Initializes a new instance of the <see cref="AdminActionTable"/> class.</summary>
    /// <exception cref="InvalidOperationException">A kind has no part, or two.</exception>
    public AdminActionTable(params ReadOnlySpan<IAdminAct> acts)
    {
        foreach (IAdminAct act in acts)
        {
            foreach (WorldAdminActionKind kind in act.Kinds)
            {
                if (_acts[(byte)kind] is not null)
                {
                    throw new InvalidOperationException($"{kind} has two admin acts.");
                }

                _acts[(byte)kind] = act;
            }
        }

        foreach (WorldAdminActionKind kind in Enum.GetValues<WorldAdminActionKind>())
        {
            if (_acts[(byte)kind] is null)
            {
                throw new InvalidOperationException($"{kind} has no admin act.");
            }
        }
    }

    /// <summary>Runs an action, or answers <see cref="OpStatus.Invalid"/> for a kind this world does not know.</summary>
    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        _acts[(byte)request.Kind] is { } act ? act.RunLocked(request) : WorldAdminOutcome.Failed(OpStatus.Invalid);
}
