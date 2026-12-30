// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Actors;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>Resolves what a replicated NPC archetype offers (trading, forging), as the session knows it.</summary>
public interface INpcCapabilityLookup
{
    /// <summary>Gets the capabilities of NPC archetype <paramref name="archetypeId"/> (<see cref="NpcCapabilities.None"/> when unknown).</summary>
    NpcCapabilities GetNpcCapabilities(ushort archetypeId);
}
