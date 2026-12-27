// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>What a monster's body shows of its mood this frame.</summary>
/// <param name="Notice">Progress of the start of one that has noticed somebody; negative when it does not show.</param>
/// <param name="GiveUp">Progress of the shake of one that gives up; negative when it does not show.</param>
/// <param name="Low">Share of the lowered head it keeps afterwards.</param>
/// <param name="Weary">Share of the weary stance.</param>
/// <param name="Breathed">Seconds its breath runs ahead of one that is fresh.</param>
internal readonly record struct Feeling(float Notice, float GiveUp, float Low, float Weary, float Breathed)
{
    /// <summary>Gets a body that shows no mood.</summary>
    public static Feeling None => new(-1f, -1f, 0f, 0f, 0f);
}
