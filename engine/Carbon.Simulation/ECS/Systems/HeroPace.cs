// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS.Components;

namespace Carbon.Simulation.ECS.Systems;

/// <summary>
/// How fast a hero goes, the one rule of the server and of the client that predicts it: the pace of walking, sprinting,
/// flying or riding, then what stats, needs and statuses make of it. Who stands still is the caller's to say.
/// </summary>
public static class HeroPace
{
    /// <summary>
    /// Gets the speed in world units per second. The order of multiplication is part of the rule: both sides must get the
    /// same bits.
    /// </summary>
    /// <param name="flying">Whether the hero flies (ADR-078); a saddle counts for nothing then.</param>
    /// <param name="sprinting">Whether they sprint, or fly fast; the caller refuses a sprint in the saddle.</param>
    /// <param name="mountSpeed">The mount's multiplier of the walk, 0 without one.</param>
    /// <param name="statsScale">What stats, gear and race make of it.</param>
    /// <param name="creative">Whether the hero is creative: hunger, tiredness and poisoning slow them by nothing.</param>
    /// <param name="needsScale">What hunger, tiredness and food poisoning leave of it.</param>
    /// <param name="statusScale">What the status effects leave of it.</param>
    public static float Speed(
        bool flying,
        bool sprinting,
        float mountSpeed,
        float statsScale,
        bool creative,
        float needsScale,
        float statusScale)
    {
        float pace = flying
            ? MovementSystem.SprintSpeed * (sprinting ? CreativeColliders.FlightSprintMultiplier : CreativeColliders.FlightSpeedMultiplier)
            : (sprinting ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed * (mountSpeed > 0f ? mountSpeed : 1f));
        return pace * statsScale * (creative ? 1f : needsScale) * statusScale;
    }
}
