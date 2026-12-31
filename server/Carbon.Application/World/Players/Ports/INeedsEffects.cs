// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;
using Carbon.Survival.Config;

namespace Carbon.Application.World.Players.Ports;

/// <summary>How hunger, thirst and fatigue change what a body regains.</summary>
internal interface INeedsEffects
{
    /// <summary>Gets the factor on health regeneration.</summary>
    float HealthRegenMultiplier(Entity entity, NeedsConfig needsConfig);
}
