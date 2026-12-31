// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Pets;

namespace Carbon.Application.World.Players.Pets;

/// <summary>What the owner of a pet is told in its next status, and whether one is due.</summary>
internal sealed class PetNews
{
    /// <summary>Gets what happened.</summary>
    public PetResult Result { get; private set; }

    /// <summary>Gets where the pet is.</summary>
    public PetPresence Presence { get; private set; }

    /// <summary>Gets what the pet points at.</summary>
    public Vector2? Hint { get; private set; }

    /// <summary>Gets whether a status is due.</summary>
    public bool IsDue { get; private set; }

    /// <summary>Something happened.</summary>
    public void Tell(PetResult result)
    {
        this.Result = result;
        this.IsDue = true;
    }

    /// <summary>Something the status shows changed.</summary>
    public void Stir() => this.IsDue = true;

    /// <summary>A status is due only when <paramref name="hasNews"/>, such as for an owner who has pets.</summary>
    public void Restate(bool hasNews) => this.IsDue = hasNews;

    /// <summary>The pet is now <paramref name="presence"/>.</summary>
    public void Become(PetPresence presence)
    {
        if (presence != this.Presence)
        {
            this.Presence = presence;
            this.IsDue = true;
        }
    }

    /// <summary>The pet points somewhere else.</summary>
    public void Point(Vector2? hint)
    {
        this.Hint = hint;
        this.IsDue = true;
    }

    /// <summary>A pet that is away points at nothing.</summary>
    public void DropHint() => this.Hint = null;

    /// <summary>The status went out.</summary>
    public void Sent()
    {
        this.Result = PetResult.None;
        this.IsDue = false;
    }
}
