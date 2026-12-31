// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>
/// Arrows are heard as they appear and where they vanish. Those in the air at the first look in a world, or when the link
/// came back, are no news, and forgetting them rings no hit. Allocation-free after construction.
/// </summary>
internal sealed class ArrowVoice(GameAudio audio)
{
    private const int Capacity = 64;

    private readonly SightMemory _sight = new(Capacity);
    private readonly Vector2[] _positions = new Vector2[Capacity];

    /// <summary>Starts a look at who is in sight.</summary>
    public void Look() => _sight.Look();

    /// <summary>Takes one arrow in sight.</summary>
    public void Observe(in RemoteEntityView arrow)
    {
        Sighting sighting = _sight.See(arrow.NetworkId);
        if (!sighting.IsRemembered)
        {
            return;
        }

        _positions[sighting.Slot] = arrow.Position;
        if (!sighting.Here && !_sight.IsFirstLook)
        {
            audio.PlayAt(AudioCueIds.ProjectileLaunch, arrow.Position);
        }
    }

    /// <summary>Says where the arrows that left since the last frame struck; call it after they were all observed.</summary>
    public void Land()
    {
        for (int slot = 0; slot < Capacity; slot++)
        {
            if (_sight.IsGone(slot))
            {
                audio.PlayAt(AudioCueIds.ProjectileImpact, _positions[slot]);
            }
        }
    }

    /// <summary>Forgets every arrow.</summary>
    public void Forget() => _sight.Forget();
}
