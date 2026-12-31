// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The waits of the local player's skills and the shared cast lock (ADR-048).</summary>
public interface ISkillWaitsView
{
    /// <summary>Gets the seconds left before <paramref name="skillId"/> can be used again.</summary>
    float Cooldown(ushort skillId);

    /// <summary>Gets the seconds left on the shared lock blocking other skills and basic attacks.</summary>
    float LockRemaining { get; }

    /// <summary>Gets the whole duration of the shared lock, for the HUD's sweep.</summary>
    float LockDuration { get; }
}
