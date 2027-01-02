// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.App.Audio.Voices.World;

/// <summary>The loops of the world around the hero: the nearest furnace and campfire, the wind of a deep shaft, and rain where it can be heard.</summary>
internal sealed class HearthVoice(GameAudio audio)
{
    private const float AudibleRain = 0.15f;

    private readonly SoundLoop _furnace = new(AudioCueIds.Furnace);
    private readonly SoundLoop _campfire = new(AudioCueIds.Campfire);
    private readonly SoundLoop _wind = new(AudioCueIds.ShaftWind);
    private readonly SoundLoop _rain = new(AudioCueIds.Rain);
    private readonly SoundLoop _rainOnRoof = new(AudioCueIds.RainOnRoof);

    /// <summary>Keeps the loops that this frame asks for.</summary>
    public void Update(in Surroundings around, Vector2 hero)
    {
        audio.Keep(_furnace, around.Fires.Furnace is not null, around.Fires.Furnace ?? default);
        audio.Keep(_campfire, around.Fires.Campfire is not null, around.Fires.Campfire ?? default);
        audio.Keep(_wind, around.Fires.Shaft is not null, around.Fires.Shaft ?? default);
        bool raining = around.Rain.Intensity > AudibleRain && around.WorldKind != WorldKind.Dungeon;
        audio.Keep(_rain, raining && around.Rain.Place == RainPlace.OpenSky, hero);
        audio.Keep(_rainOnRoof, raining && around.Rain.Place == RainPlace.Roof, hero);
    }
}
