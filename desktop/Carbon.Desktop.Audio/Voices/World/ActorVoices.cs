// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Creatures;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.Combat;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>
/// The voices of the actors around the hero: a creature's windup, strike, hurt and death, and another player's swing or cast.
/// It remembers each actor by network id, also a while after it left, so a killing blow that arrives after the despawn
/// still finds its family. Allocation-free after construction.
/// </summary>
internal sealed class ActorVoices
{
    /// <summary>Shortest time between two voices of one actor.</summary>
    public const float ActorQuietSeconds = 0.25f;

    /// <summary>Distance from the listener (world pixels) at which actors stop being heard.</summary>
    public const float HearingDistance = 720f;

    private const int Capacity = 256;

    private readonly GameAudio _audio;
    private readonly CreatureChoir _choir;
    private readonly SightMemory _sight = new(Capacity);
    private readonly Actor[] _actors = new Actor[Capacity];
    private ReadOnlyMemory<Passer> _passers;
    private double _now;

    public ActorVoices(GameAudio audio)
    {
        _audio = audio;
        _choir = new CreatureChoir(audio);
    }

    /// <summary>Lets the time pass that keeps one actor quiet.</summary>
    public void Advance(float dt) => _now += dt;

    /// <summary>Takes who of those in sight a boat, a mount or water carries in this frame.</summary>
    public void Carry(ReadOnlyMemory<Passer> passers) => _passers = passers;

    /// <summary>Starts a look at who is in sight.</summary>
    public void Look() => _sight.Look();

    /// <summary>Forgets every actor.</summary>
    public void Forget() => _sight.Forget();

    /// <summary>Voices what one visible monster or player started since the last frame.</summary>
    public void Observe(in RemoteEntityView entity)
    {
        if (entity.Kind is not (EntityKind.Monster or EntityKind.Player) || !this.IsAudible(entity.Position))
        {
            return;
        }

        Sighting sighting = _sight.See(entity.NetworkId);
        if (!sighting.IsRemembered)
        {
            return;
        }

        int slot = sighting.Slot;
        if (!sighting.Known)
        {
            _actors[slot] = default;
        }

        ref Actor actor = ref _actors[slot];
        AttackPhase before = actor.Phase;
        float swingBefore = actor.Swing;
        actor.Kind = entity.Kind;
        actor.Family = entity.Kind == EntityKind.Monster ? CreatureFamilies.Of(entity.ArchetypeId) : null;
        actor.Boss = entity.Rank == MonsterRank.Boss;
        actor.Phase = entity.Attack.Phase;
        actor.Swing = entity.AttackAnimRemaining;
        ActionAnimationKind shown = actor.Act;
        actor.Act = entity.ActiveActionKind;
        bool heard = ActPicture.IsAct(entity.ActiveActionKind)
            ? this.IsAtContact(in entity, fresh: shown != entity.ActiveActionKind || entity.AttackAnimRemaining > swingBefore, swingBefore)
            : entity.AttackAnimRemaining > swingBefore;
        // Someone who just came into view may be mid-attack already: note where they are and say nothing.
        if (!sighting.Here)
        {
            return;
        }

        if (entity.Kind == EntityKind.Player)
        {
            // Weapon swings, the hammer and skills; a meal is not heard. A skill does not wait for the quiet time a swing set.
            if (heard && !entity.SilentAct && (_now >= actor.ReadyAt || IsSkill(entity.ActiveActionKind)) &&
                (WorldSoundCues.OtherHandCue(entity.ActiveActionKind) ?? WorldSoundCues.OtherCastCue(entity.ActiveActionKind)) is { } act)
            {
                actor.Voice = _audio.Start(act, entity.Position);
                actor.ReadyAt = _now + ActorQuietSeconds;
            }

            return;
        }

        if (before == AttackPhase.None && actor.Phase == AttackPhase.Windup)
        {
            this.Speak(ref actor, CreatureSound.Windup, entity.Position);
        }
        else if ((before == AttackPhase.Windup && actor.Phase is AttackPhase.Travel or AttackPhase.Active or AttackPhase.Recovery) ||
            (before == AttackPhase.None && actor.Phase is AttackPhase.Travel or AttackPhase.Active))
        {
            this.Speak(ref actor, CreatureSound.Strike, entity.Position);
        }
    }

    /// <summary>Voices a hit that landed on <paramref name="networkId"/> and says who that was.</summary>
    public DefenderVoice Hit(ulong networkId, Vector2 position, bool killed)
    {
        int slot = _sight.Find(networkId);
        if (slot < 0)
        {
            return DefenderVoice.Unknown;
        }

        ref Actor actor = ref _actors[slot];
        if (actor.Kind == EntityKind.Player)
        {
            return DefenderVoice.Player;
        }

        if (actor.Family is null)
        {
            return DefenderVoice.Unknown;
        }

        this.Speak(ref actor, killed ? CreatureSound.Death : CreatureSound.Hurt, position);
        return DefenderVoice.Creature;
    }

    // The acts only a skill makes: by its element, or with the weapon.
    private static bool IsSkill(ActionAnimationKind kind) =>
        kind is ActionAnimationKind.SpinSlash or ActionAnimationKind.VolleyShot || WorldSoundCues.OtherCastCue(kind) is not null;

    // An act sounds when it lands, a swing as it starts (ADR-135).
    private bool IsAtContact(in RemoteEntityView entity, bool fresh, float swingBefore)
    {
        float duration = entity.AttackAnimDuration;
        if (entity.AttackAnimRemaining <= 0f || duration <= 0f)
        {
            return false;
        }

        float from = fresh ? 0f : 1f - (swingBefore / duration);
        return ActPicture.PassesContact(entity.ActiveActionKind, mends: false, from, 1f - (entity.AttackAnimRemaining / duration)) &&
            ActPicture.IsShown(entity.ActiveActionKind, ActorGait.IsDrawnWalking(entity.Velocity), carried: this.IsCarried(entity.NetworkId));
    }

    private bool IsCarried(ulong networkId)
    {
        ReadOnlySpan<Passer> passers = _passers.Span;
        for (int i = 0; i < passers.Length; i++)
        {
            if (passers[i].NetworkId == networkId)
            {
                return passers[i].Carried;
            }
        }

        return false;
    }

    private bool IsAudible(Vector2 position) =>
        Vector2.DistanceSquared(position, _audio.Engine.ListenerPosition) < HearingDistance * HearingDistance;

    private void Speak(ref Actor actor, CreatureSound sound, Vector2 position)
    {
        if (actor.Family is not { } family || !this.IsAudible(position))
        {
            return;
        }

        // A death is never held back by the hurt just before it: it takes over the actor's own voice.
        bool death = sound == CreatureSound.Death;
        if (death)
        {
            _audio.Stop(actor.Voice);
        }
        else if (_now < actor.ReadyAt)
        {
            return;
        }

        if (!_choir.TryStart(CreatureFamilies.Cue(family, sound, actor.Boss), position, out SoundHandle handle))
        {
            return;
        }

        actor.Voice = handle;
        actor.ReadyAt = _now + ActorQuietSeconds;
    }

    private struct Actor
    {
        public EntityKind Kind;
        public CreatureFamily? Family;
        public bool Boss;
        public AttackPhase Phase;
        public float Swing;
        public ActionAnimationKind Act;
        public double ReadyAt;
        public SoundHandle Voice;
    }
}
