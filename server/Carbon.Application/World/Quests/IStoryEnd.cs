// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Quests;

/// <summary>Hears the last answer of the story as it is taken (ADR-223 D6). Call under the world lock.</summary>
internal interface IStoryEnd
{
    /// <summary>The story of <paramref name="state"/> ended with <paramref name="answer"/> to <c>root_fire</c>, 1 or 2.</summary>
    void OnStoryEndedLocked(PlayerState state, byte answer);
}
