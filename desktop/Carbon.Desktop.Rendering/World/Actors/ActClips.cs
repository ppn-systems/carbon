// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Which clip of the hero draws an act in a view: one for front and back, one for the profile.</summary>
internal static class ActClips
{
    /// <summary>Gets the clip, or <see langword="null"/> when <paramref name="kind"/> is no act.</summary>
    /// <param name="kind">The action.</param>
    /// <param name="facing">Where the actor is drawn facing.</param>
    /// <param name="bothHands">A reach for a chest takes both.</param>
    /// <param name="quick">Mending what is carried is two quick strokes.</param>
    public static string? Of(ActionAnimationKind kind, Direction8 facing, bool bothHands = false, bool quick = false)
    {
        bool side = facing is not (Direction8.North or Direction8.South);
        return ActAnimations.ActOf(kind) switch
        {
            PlayerAct.Eat => ActorClipResolver.EatClip,
            PlayerAct.Drink => side ? "drink_side" : "drink",
            PlayerAct.Reach when bothHands => side ? "reach_both_side" : "reach_both",
            PlayerAct.Reach => side ? "reach_side" : "reach",
            PlayerAct.Hammer when quick => side ? "hammer_quick_side" : "hammer_quick",
            PlayerAct.Hammer => side ? "hammer_side" : "hammer",
            PlayerAct.Fell => side ? "fell_side" : "fell",
            PlayerAct.Till => side ? "till_side" : "till",
            PlayerAct.Sow => side ? "sow_side" : "sow",
            PlayerAct.Pour => side ? "pour_side" : "pour",
            PlayerAct.Pluck => side ? "pluck_side" : "pluck",
            PlayerAct.Dig => side ? "dig_side" : "dig",
            PlayerAct.Kneel => side ? "kneel_side" : "kneel",
            PlayerAct.None or PlayerAct.Swing or _ => null,
        };
    }
}
