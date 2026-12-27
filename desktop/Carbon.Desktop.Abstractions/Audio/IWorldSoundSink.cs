// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Events;

namespace Carbon.Desktop.Abstractions.Audio;

/// <summary>
/// Receives the world feedback events the renderer drains each frame so the audio layer can voice them (ADR-057).
/// The drains have a single reader, so the consumers forward here instead of audio draining a second time.
/// </summary>
public interface IWorldSoundSink
{
    /// <summary>A strike reached contact (same moment as its flash and shake).</summary>
    /// <param name="hit">The strike.</param>
    void OnStrikeContact(in StrikeImpactEvent hit);

    /// <summary>A prop (tree, ore, structure) took a hit.</summary>
    /// <param name="impact">The impact.</param>
    /// <param name="isLocalStrike">Whether the local hero struck it.</param>
    void OnPropImpact(in PropImpactEvent impact, bool isLocalStrike);

    /// <summary>A stage broke off a motherlode (ADR-194 D8).</summary>
    /// <param name="position">Where the mass stands.</param>
    /// <param name="wakesPack">Whether the noise brings a pack out of the dark.</param>
    void OnMotherlodeStage(System.Numerics.Vector2 position, bool wakesPack);

    /// <summary>A felled tree met the ground.</summary>
    /// <param name="position">Where its crown lies.</param>
    void OnTreeLanded(System.Numerics.Vector2 position);

    /// <summary>An item broke.</summary>
    /// <param name="itemBreak">The break.</param>
    void OnItemBreak(in ItemBreakEvent itemBreak);

    /// <summary>A sprite VFX was spawned (skills, telegraphs, explosions).</summary>
    /// <param name="vfx">The VFX request.</param>
    void OnWorldVfx(in WorldVfxEvent vfx);
}
