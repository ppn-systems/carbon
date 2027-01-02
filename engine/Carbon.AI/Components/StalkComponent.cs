// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.AI.Components;

/// <summary>
/// What an actor in <see cref="AiState.Stalk"/> follows, and how. Whoever sent it writes <paramref name="Target"/>,
/// <paramref name="KeepDistance"/> and <paramref name="IsLeaving"/>; the state writes <paramref name="UnseenSeconds"/>.
/// </summary>
/// <param name="Target">Who is followed.</param>
/// <param name="KeepDistance">How near it may come, in world units: the edge of the target's light, or the reach of its leap.</param>
/// <param name="IsLeaving">Whether it runs from the target to be gone.</param>
/// <param name="UnseenSeconds">How long the target has been out of its sight.</param>
public readonly record struct StalkComponent(Entity Target, float KeepDistance, bool IsLeaving = false, float UnseenSeconds = 0f);
