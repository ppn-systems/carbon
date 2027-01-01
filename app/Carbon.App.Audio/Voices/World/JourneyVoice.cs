// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.App.Audio.Voices.World;

/// <summary>A journey to another world: by airship to and from the town, and through a portal else.</summary>
internal sealed class JourneyVoice(GameAudio audio)
{
    /// <summary>Plays the journey, if there was one, and says whether there was.</summary>
    public bool Update(in Surroundings now, in Surroundings before)
    {
        if (string.Equals(now.WorldId, before.WorldId, StringComparison.Ordinal))
        {
            return false;
        }

        // No airship flies to or from an arena, whatever its kind.
        bool airship = (now.WorldKind == WorldKind.TownHub || before.WorldKind == WorldKind.TownHub) &&
            !ArenaWorlds.Contains(now.WorldId) && !ArenaWorlds.Contains(before.WorldId);
        audio.Play(WorldSoundCues.TravelCue(airship));
        return true;
    }
}
