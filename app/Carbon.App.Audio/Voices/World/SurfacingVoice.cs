// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Playback;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// Sounds a monster that shows itself out of hiding (ADR-227 D10): a splash, and in the Sea of Fire the hiss of the lava.
/// Allocation-free.
/// </summary>
internal sealed class SurfacingVoice(GameAudio audio)
{
    private const int Remembered = 8;

    // A view is this old at most on the first frame that shows it coming up.
    private const float Fresh = 0.25f;

    private readonly ulong[] _heard = new ulong[Remembered];
    private int _next;

    /// <summary>Takes one entity in sight.</summary>
    public void Observe(in RemoteEntityView entity, bool inFire)
    {
        if (entity.Kind != EntityKind.Monster || entity.EmergeSeconds > Fresh)
        {
            return;
        }

        for (int i = 0; i < _heard.Length; i++)
        {
            if (_heard[i] == entity.NetworkId)
            {
                return;
            }
        }

        _heard[_next] = entity.NetworkId;
        _next = (_next + 1) % Remembered;
        audio.PlayAt(AudioCueIds.Splash, entity.Position);
        if (inFire)
        {
            audio.PlayAt(AudioCueIds.SkillFire, entity.Position);
        }
    }
}
