// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Presence;

/// <summary>
/// How long an act runs (ADR-135). The server tells no second copy of an act while it runs, and the client draws it this
/// long. A swing is drawn as long as its weapon's attack takes; the value here is the shortest of those.
/// </summary>
public static class PlayerActDurations
{
    /// <summary>Gets the length of <paramref name="act"/> in seconds; 0 for <see cref="PlayerAct.None"/>.</summary>
    public static float Seconds(PlayerAct act) => act switch
    {
        PlayerAct.Swing => 0.30f,
        PlayerAct.Eat => 0.56f,
        PlayerAct.Drink => 0.60f,
        PlayerAct.Reach => 0.30f,
        PlayerAct.Hammer => 0.42f,
        PlayerAct.Fell => 0.48f,
        PlayerAct.Till => 0.55f,
        PlayerAct.Sow => 0.45f,
        PlayerAct.Pour => 0.80f,
        PlayerAct.Pluck => 0.40f,
        PlayerAct.Dig => 0.70f,
        PlayerAct.Kneel => 1.2f,
        PlayerAct.None or _ => 0f,
    };
}
