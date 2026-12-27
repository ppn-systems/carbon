// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// The one table of which animation an act is drawn with (ADR-135), and the way back read from it. A swing has none here:
/// it is drawn as what the hand holds.
/// </summary>
public static class ActAnimations
{
    private static readonly PlayerAct[] s_actByKind = Reverse();

    /// <summary>Gets the animation of <paramref name="act"/>, <see cref="ActionAnimationKind.None"/> for a swing or none.</summary>
    public static ActionAnimationKind KindOf(PlayerAct act) => act switch
    {
        PlayerAct.Eat => ActionAnimationKind.ConsumeItem,
        PlayerAct.Drink => ActionAnimationKind.Drink,
        PlayerAct.Reach => ActionAnimationKind.Reach,
        PlayerAct.Hammer => ActionAnimationKind.Hammer,
        PlayerAct.Fell => ActionAnimationKind.Fell,
        PlayerAct.Till => ActionAnimationKind.Till,
        PlayerAct.Sow => ActionAnimationKind.Sow,
        PlayerAct.Pour => ActionAnimationKind.Pour,
        PlayerAct.Pluck => ActionAnimationKind.Pluck,
        PlayerAct.Dig => ActionAnimationKind.Dig,
        PlayerAct.Kneel => ActionAnimationKind.Kneel,
        PlayerAct.None or PlayerAct.Swing or _ => ActionAnimationKind.None,
    };

    /// <summary>Gets the act <paramref name="kind"/> draws, <see cref="PlayerAct.None"/> for an attack or a skill.</summary>
    public static PlayerAct ActOf(ActionAnimationKind kind) => s_actByKind[(byte)kind];

    private static PlayerAct[] Reverse()
    {
        PlayerAct[] acts = new PlayerAct[byte.MaxValue + 1];
        foreach (PlayerAct act in Enum.GetValues<PlayerAct>())
        {
            ActionAnimationKind kind = KindOf(act);
            if (kind != ActionAnimationKind.None)
            {
                acts[(byte)kind] = act;
            }
        }

        return acts;
    }
}
