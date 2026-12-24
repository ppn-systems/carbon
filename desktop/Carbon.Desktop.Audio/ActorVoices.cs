// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Graphics.Audio.Voices;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The voices of the actors around the hero: a creature's windup, strike, hurt and death, and another player's swing.
/// It remembers each actor by network id, also a while after it left, so a killing blow that arrives after the despawn
/// still finds its family. Allocation-free after construction.
/// </summary>
internal sealed class ActorVoices
{
    /// <summary>Most creature voices at once; the nearest keep theirs.</summary>
    public const int MaxCreatureVoices = 6;

    /// <summary>Shortest time between two voices of one actor.</summary>
    public const float ActorQuietSeconds = 0.25f;

    /// <summary>Distance from the listener (world pixels) at which actors stop being heard.</summary>
    public const float HearingDistance = 720f;

    private const int Capacity = 128;

    private readonly GameAudio _audio;
    private readonly ulong[] _ids = new ulong[Capacity];
    private readonly Actor[] _actors = new Actor[Capacity];
    private readonly Voice[] _voices = new Voice[MaxCreatureVoices];
    private double _now;
    private uint _frame = 1;

    public ActorVoices(GameAudio audio) => _audio = audio;

    /// <summary>Starts a frame.</summary>
    public void Advance(float dt)
    {
        _now += dt;
        _frame++;
    }

    /// <summary>Forgets every actor (the world changed).</summary>
    public void Reset()
    {
        Array.Clear(_ids);
        Array.Clear(_actors);
    }

    /// <summary>Voices what one visible monster or player started since the last frame.</summary>
    public void Observe(in RemoteEntityView entity)
    {
        if (entity.Kind is not (EntityKind.Monster or EntityKind.Player) || !this.IsAudible(entity.Position))
        {
            return;
        }

        int slot = this.Find(entity.NetworkId);
        // Someone who just came into view may be mid-attack already: note where they are and say nothing.
        bool known = slot >= 0 && _actors[slot].SeenFrame == _frame - 1;
        if (slot < 0)
        {
            slot = this.Claim(entity.NetworkId);
            if (slot < 0)
            {
                return;
            }
        }

        ref Actor actor = ref _actors[slot];
        AttackPhase before = actor.Phase;
        float swingBefore = actor.Swing;
        actor.Kind = entity.Kind;
        actor.Family = entity.Kind == EntityKind.Monster ? CreatureFamilies.Of(entity.ArchetypeId) : null;
        actor.Boss = entity.Rank == MonsterRank.Boss;
        actor.Phase = entity.Attack.Phase;
        actor.Swing = entity.AttackAnimRemaining;
        actor.SeenFrame = _frame;
        if (!known)
        {
            return;
        }

        if (entity.Kind == EntityKind.Player)
        {
            if (entity.AttackAnimRemaining > swingBefore && _now >= actor.ReadyAt)
            {
                actor.Voice = _audio.Start(SwingCue(entity.ActiveActionKind), entity.Position);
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
        int slot = this.Find(networkId);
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

    // A player's skills, meals and building are heard through their own effects or not at all: only the weapon swings.
    private static string SwingCue(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash or ActionAnimationKind.AxeChop or
        ActionAnimationKind.PickaxeMine or ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot or
        ActionAnimationKind.StaffCast => WorldSoundCues.ActionCue(kind, consumableIsDrink: false)!,
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.ConsumeItem or
        ActionAnimationKind.PlaceStructure or ActionAnimationKind.ArcaneWave or ActionAnimationKind.SelfAura or
        ActionAnimationKind.MonsterBowShot or ActionAnimationKind.MonsterSpellCast or ActionAnimationKind.MonsterHeavySlam or
        ActionAnimationKind.Punch or ActionAnimationKind.EarthSlam or ActionAnimationKind.ShadowDash or ActionAnimationKind.FlameBurst or
        ActionAnimationKind.LightningStrike or ActionAnimationKind.GuardAegis or _ => WorldSoundCues.ActionCue(ActionAnimationKind.Punch, consumableIsDrink: false)!,
    };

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
            _audio.Engine.Stop(actor.Voice);
        }
        else if (_now < actor.ReadyAt)
        {
            return;
        }

        int free = this.FreeVoice(position);
        if (free < 0)
        {
            return;
        }

        actor.Voice = _audio.Start(CreatureFamilies.Cue(family, sound, actor.Boss), position);
        _voices[free] = new Voice { Handle = actor.Voice, Position = position };
        actor.ReadyAt = _now + ActorQuietSeconds;
    }

    // A silent slot, or else the farthest voice when the newcomer is nearer than it.
    private int FreeVoice(Vector2 position)
    {
        Vector2 listener = _audio.Engine.ListenerPosition;
        int farthest = -1;
        float distance = Vector2.DistanceSquared(position, listener);
        for (int i = 0; i < _voices.Length; i++)
        {
            if (!_audio.Engine.IsPlaying(_voices[i].Handle))
            {
                return i;
            }

            float other = Vector2.DistanceSquared(_voices[i].Position, listener);
            if (other > distance)
            {
                farthest = i;
                distance = other;
            }
        }

        if (farthest >= 0)
        {
            _audio.Engine.Stop(_voices[farthest].Handle);
        }

        return farthest;
    }

    private int Find(ulong networkId) => networkId == 0 ? -1 : Array.IndexOf(_ids, networkId);

    // The slot seen longest ago; none when every slot was seen this frame or the last.
    private int Claim(ulong networkId)
    {
        int oldest = 0;
        for (int i = 1; i < Capacity; i++)
        {
            if (_actors[i].SeenFrame < _actors[oldest].SeenFrame)
            {
                oldest = i;
            }
        }

        if (_actors[oldest].SeenFrame >= _frame - 1)
        {
            return -1;
        }

        _ids[oldest] = networkId;
        _actors[oldest] = default;
        return oldest;
    }

    private struct Actor
    {
        public EntityKind Kind;
        public CreatureFamily? Family;
        public bool Boss;
        public AttackPhase Phase;
        public float Swing;
        public uint SeenFrame;
        public double ReadyAt;
        public AudioVoiceHandle Voice;
    }

    private struct Voice
    {
        public AudioVoiceHandle Handle;
        public Vector2 Position;
    }
}
