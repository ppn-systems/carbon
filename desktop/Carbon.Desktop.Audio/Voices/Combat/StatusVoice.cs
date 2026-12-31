// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>
/// The status effects that are heard as they begin: on the hero, and on others who were already in sight. Allocation-free
/// after construction.
/// </summary>
internal sealed class StatusVoice(GameAudio audio)
{
    private const int Capacity = 256;
    private const ActorVisualEffectMask Heard = ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste | ActorVisualEffectMask.Preparing;

    private readonly SightMemory _sight = new(Capacity);
    private readonly ActorVisualEffectMask[] _effects = new ActorVisualEffectMask[Capacity];

    /// <summary>Plays what began on the hero.</summary>
    public void HearHero(ActorVisualEffectMask now, ActorVisualEffectMask before)
    {
        ActorVisualEffectMask began = now & ~before & Heard;
        if ((began & ActorVisualEffectMask.Slimed) != 0)
        {
            audio.Play(AudioCueIds.StatusSlimed);
        }

        if ((began & ActorVisualEffectMask.WarHaste) != 0)
        {
            audio.Play(AudioCueIds.StatusWarHaste);
        }

        if ((began & ActorVisualEffectMask.Preparing) != 0)
        {
            audio.Play(AudioCueIds.ForgeCharge);
        }
    }

    /// <summary>Starts a look at who is in sight.</summary>
    public void Look() => _sight.Look();

    /// <summary>Takes one actor in sight.</summary>
    public void Observe(in RemoteEntityView actor)
    {
        Sighting sighting = _sight.See(actor.NetworkId);
        if (!sighting.IsRemembered)
        {
            return;
        }

        ActorVisualEffectMask now = actor.VisualEffects & Heard;
        ActorVisualEffectMask began = sighting.Here ? now & ~_effects[sighting.Slot] : ActorVisualEffectMask.None;
        _effects[sighting.Slot] = now;
        if ((began & ActorVisualEffectMask.WarHaste) != 0)
        {
            audio.PlayAt(AudioCueIds.StatusWarHaste, actor.Position);
        }

        if ((began & ActorVisualEffectMask.Slimed) != 0)
        {
            audio.PlayAt(AudioCueIds.StatusSlimed, actor.Position);
        }

        if ((began & ActorVisualEffectMask.Preparing) != 0)
        {
            audio.PlayAt(AudioCueIds.ForgeCharge, actor.Position);
        }
    }

    /// <summary>Forgets every actor.</summary>
    public void Forget() => _sight.Forget();
}
