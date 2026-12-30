// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The local player's hunger and rest.</summary>
public interface INeedsView
{
    /// <summary>Gets the food level (hunger meter).</summary>
    float Food { get; }

    /// <summary>Gets the food capacity.</summary>
    float MaxFood { get; }

    /// <summary>Gets the hunger state: <c>0</c>=Fed, <c>1</c>=Hungry, <c>2</c>=UrgentlyHungry, <c>3</c>=Starving.</summary>
    byte HungerState { get; }

    /// <summary>Gets a value indicating whether the player has food poisoning.</summary>
    bool FoodPoisoned { get; }

    /// <summary>Gets the progress of the meal being eaten (<c>0..1</c>), or a negative value when not eating.</summary>
    float EatProgress { get; }

    /// <summary>Gets the rest level (ADR-018).</summary>
    float Rest { get; }

    /// <summary>Gets the rest capacity.</summary>
    float MaxRest { get; }

    /// <summary>Gets the rest state: <c>0</c>=Rested, <c>1</c>=Tired, <c>2</c>=VeryTired, <c>3</c>=Exhausted.</summary>
    byte RestState { get; }

    /// <summary>Gets how the player is resting.</summary>
    RestMode RestMode { get; }

    /// <summary>Gets how the own hero rests as a frame draws it (ADR-206).</summary>
    RestPicture RestPicture => default;

    /// <summary>Gets how long the soak being counted lasts in all, or <c>0</c> when none runs (ADR-213).</summary>
    uint SoakMilliseconds => 0U;

    /// <summary>Gets a number that changes whenever a soak starts or ends.</summary>
    uint SoakSerial => 0U;
}
