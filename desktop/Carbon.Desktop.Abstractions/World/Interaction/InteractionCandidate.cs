// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.World.Interaction;

/// <summary>A possible target and the distance within which the interact key may use it.</summary>
/// <param name="Target">The target.</param>
/// <param name="Radius">How far from the player, in world pixels, the target can still be used.</param>
public readonly record struct InteractionCandidate(InteractionTarget Target, float Radius);
