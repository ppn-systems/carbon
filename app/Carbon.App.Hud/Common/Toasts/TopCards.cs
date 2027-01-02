// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Common.Toasts;

/// <summary>The top-centre cards of one frame, from the one that stays highest to the one that gives way most.</summary>
internal readonly record struct TopCards(
    TopCard War,
    TopCard Connection,
    TopCard ModSync,
    TopCard Target,
    TopCard Instance,
    TopCard Defence,
    TopCard LevelUp,
    TopCard WorldEvent,
    TopCard Achievement,
    TopCard Duel = default)
{
    /// <summary>Gets the card of the village just walked into.</summary>
    public TopCard Village { get; init; }

    /// <summary>Gets the card of the land of the underworld just come into.</summary>
    public TopCard Deep { get; init; }

    /// <summary>Gets the height on the canvas the name of a land stays over: the hero's name plate; 0 without one.</summary>
    public float DeepUnder { get; init; }
}
