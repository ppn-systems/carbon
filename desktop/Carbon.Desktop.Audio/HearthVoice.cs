// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Audio;

/// <summary>The loops of the world around the hero: the nearest furnace and campfire, and rain where it can fall.</summary>
internal sealed class HearthVoice(GameAudio audio)
{
    private const float AudibleRain = 0.15f;

    private readonly SoundLoop _furnace = new(AudioCueIds.Furnace);
    private readonly SoundLoop _campfire = new(AudioCueIds.Campfire);
    private readonly SoundLoop _rain = new(AudioCueIds.Rain);

    /// <summary>Keeps the loops that this frame asks for.</summary>
    public void Update(in Surroundings around, Vector2 hero)
    {
        audio.Keep(_furnace, around.Fires.Furnace is not null, around.Fires.Furnace ?? default);
        audio.Keep(_campfire, around.Fires.Campfire is not null, around.Fires.Campfire ?? default);
        audio.Keep(_rain, around.Rain > AudibleRain && around.WorldKind != WorldKind.Dungeon, hero);
    }
}
