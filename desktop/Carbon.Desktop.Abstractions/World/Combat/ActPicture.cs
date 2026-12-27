// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// The rules of an act as a picture (ADR-135), one for drawing and sound: whether the legs may keep walking, whether it
/// shows at all where the player is, and when its contact is.
/// </summary>
public static class ActPicture
{
    /// <summary>Gets whether <paramref name="kind"/> draws an act rather than an attack or a skill.</summary>
    public static bool IsAct(ActionAnimationKind kind) => ActAnimations.ActOf(kind) != PlayerAct.None;

    /// <summary>Gets whether the legs keep walking while the arms do <paramref name="kind"/>.</summary>
    public static bool KeepsLegs(ActionAnimationKind kind) =>
        ActAnimations.ActOf(kind) is PlayerAct.Reach or PlayerAct.Sow or PlayerAct.Pluck or PlayerAct.Eat or PlayerAct.Drink;

    /// <summary>
    /// Gets whether <paramref name="kind"/> is drawn. An attack or a skill always is. An act that does not keep the legs
    /// ends when its player walks away; in a boat, on a mount and in water only eating, drinking and reaching show.
    /// </summary>
    /// <param name="kind">The action.</param>
    /// <param name="moving">Whether the player is drawn walking.</param>
    /// <param name="carried">Whether a boat, a mount or water carries the player.</param>
    public static bool IsShown(ActionAnimationKind kind, bool moving, bool carried)
    {
        if (!IsAct(kind))
        {
            return true;
        }

        if (carried)
        {
            return ActAnimations.ActOf(kind) is PlayerAct.Eat or PlayerAct.Drink or PlayerAct.Reach;
        }

        return !moving || KeepsLegs(kind);
    }

    /// <summary>
    /// Gets the part of the act after which its contact is: chips, drops, seeds and sound start there. The hero's clips
    /// carry the same mark. 0 for what is no act.
    /// </summary>
    public static float ContactFraction(ActionAnimationKind kind) => ActAnimations.ActOf(kind) switch
    {
        PlayerAct.Reach => 0.40f,
        PlayerAct.Hammer => 0.43f,
        PlayerAct.Fell => 0.46f,
        PlayerAct.Till => 0.45f,
        PlayerAct.Sow => 0.45f,
        PlayerAct.Pour => 0.25f,
        PlayerAct.Pluck => 0.42f,
        PlayerAct.Dig => 0.34f,
        PlayerAct.Kneel or PlayerAct.Drink => 0.35f,
        PlayerAct.Eat => 0.35f,
        PlayerAct.None or PlayerAct.Swing or _ => 0f,
    };

    /// <summary>
    /// Gets how many times the act's stroke is drawn: a dig lasts the server's three seconds, so the spade goes in four
    /// times; every other act is one stroke.
    /// </summary>
    public static int Strokes(ActionAnimationKind kind) => kind == ActionAnimationKind.Dig ? 4 : 1;

    /// <summary>
    /// Gets whether an act passes a contact between two moments of it, each the share of it gone by: once a stroke, and
    /// sooner while mending. What is no act has no contact.
    /// </summary>
    /// <param name="kind">The action.</param>
    /// <param name="mends">Whether the hammer mends.</param>
    /// <param name="from">The earlier moment; 0 for an act that has just begun.</param>
    /// <param name="to">The later moment.</param>
    public static bool PassesContact(ActionAnimationKind kind, bool mends, float from, float to)
    {
        float contact = ContactFraction(kind, mends);
        int strokes = Strokes(kind);
        for (int i = 0; contact > 0f && i < strokes; i++)
        {
            float at = (i + contact) / strokes;
            if (from < at && to >= at)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the contact of the clip an action plays: mending is two quick strokes and lands sooner.</summary>
    public static float ContactFraction(ActionAnimationKind kind, bool mends) =>
        mends && kind == ActionAnimationKind.Hammer ? 0.30f : ContactFraction(kind);

    /// <summary>
    /// Gets the seconds of a weapon swing another actor's arm is posed by: none while the action is drawn, and none for an
    /// act that is not shown, which leaves the arm at rest.
    /// </summary>
    public static float SwingSeconds(ActionAnimationKind kind, bool shown, float remaining) =>
        shown || IsAct(kind) ? 0f : remaining;
}
