// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// One replicated figure (another player, a monster, a villager, a pet or ground loot): who it is, what it wears, where it
/// stands and its health. What it does it keeps in parts of its own, and it takes a frame by itself.
/// </summary>
internal sealed class RemoteEntityState
{
    public ulong NetworkId { get; private init; }
    public EntityKind Kind { get; private init; }
    public ushort ArchetypeId { get; private init; }
    public MonsterRank Rank { get; private init; }
    public CharacterLook Look { get; private init; }
    public string Name { get; private init; } = string.Empty;
    public string? NameKey { get; private init; }
    public float Radius { get; private init; }
    public int LootCount { get; private init; }
    public LootCurrency LootCurrency { get; private init; }
    public ulong LootOwnerNetworkId { get; private init; }
    public ushort Level { get; private init; }

    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public Vector2 FacingDir { get; private set; } = new(0f, 1f);
    public float JumpHeight { get; private set; }
    public float CurrentHealth { get; private set; }
    public float MaxHealth { get; private set; }

    public ulong Power { get; private set; }
    public FigureOutfit Outfit { get; private set; }

    /// <summary>Gets the replicated status effects and rare spawn traits (ADR-067).</summary>
    public ActorVisualEffectMask VisualEffects { get; private set; }

    public float LootProtectionRemaining { get; private set; }
    public float HitFlashTimer { get; private set; }

    /// <summary>Gets the seconds since the figure first came into view.</summary>
    public float SpawnAgeSeconds { get; private set; }

    /// <summary>Gets what it is drawn doing with its body.</summary>
    public RunningAction Action { get; } = new();

    /// <summary>Gets how far along the facing the running ground skill lands; 0 for any other swing.</summary>
    public float ImpactDistance { get; private set; }

    /// <summary>Gets the item of the running act; 0 for any other swing.</summary>
    public ushort ActItemId { get; private set; }

    /// <summary>Gets what was last told of this player's cast.</summary>
    public RemoteCast Cast { get; private set; }

    /// <summary>Gets whether the act shown is one that is not heard.</summary>
    public bool SilentAct { get; private set; }

    public AnnouncedAttack Attack { get; } = new();
    public FigureDeath Death { get; } = new();
    public FigureArrival Arrival { get; private init; } = new(float.PositiveInfinity);
    public SnapshotInterpolationBuffer Interpolation { get; } = new(16);

    /// <summary>Gets what a villager's eyes are on; <see langword="null"/> for every other figure.</summary>
    public VillagerRegard? Regard { get; private init; }

    /// <summary>Gets how a pet has been standing; <see langword="null"/> for every other figure.</summary>
    public PetRepose? Repose { get; private init; }

    public static RemoteEntityState FromSpawn(EntitySpawn pkt, string? nameKey) => new()
    {
        NetworkId = pkt.NetworkId,
        Kind = pkt.Kind,
        ArchetypeId = pkt.ArchetypeId,
        Rank = pkt.MonsterRank <= (byte)MonsterRank.Boss ? (MonsterRank)pkt.MonsterRank : MonsterRank.Normal,
        Regard = pkt.Kind == EntityKind.Npc ? new VillagerRegard(pkt.NetworkId) : null,
        Repose = pkt.Kind == EntityKind.Pet ? new PetRepose() : null,
        Look = CharacterLook.TryCreate(pkt.RaceId, pkt.BodyType, pkt.AppearanceOptions, out CharacterLook look) ? look : default,
        Name = pkt.Name,
        NameKey = nameKey,
        Position = new Vector2(pkt.PositionX, pkt.PositionY),
        Velocity = new Vector2(pkt.VelocityX, pkt.VelocityY),
        Radius = pkt.Radius > 0f ? pkt.Radius : 7f,
        CurrentHealth = pkt.CurrentHealth,
        MaxHealth = pkt.MaxHealth,
        Outfit = FigureOutfit.Of(pkt),
        Level = Math.Max((ushort)1, pkt.Level),
        Power = HeroVitals.AtLeast(pkt.Power),
        LootCount = pkt.LootCount,
        VisualEffects = (ActorVisualEffectMask)pkt.VisualEffects,
        Arrival = new FigureArrival(ArrivalClock.Start((ActorVisualEffectMask)pkt.VisualEffects)),
        LootCurrency = pkt.LootCurrency,
        LootOwnerNetworkId = pkt.LootOwnerNetworkId,
        LootProtectionRemaining = pkt.LootProtectionMs / 1000f,
    };

    /// <summary>Takes the place of <paramref name="earlier"/>, the same figure told again: its age, facing and cast stay.</summary>
    public void TakeOver(RemoteEntityState earlier)
    {
        this.SpawnAgeSeconds = earlier.SpawnAgeSeconds;
        this.FacingDir = earlier.FacingDir;
        this.Cast = earlier.Cast;
        this.Arrival.GoOnFrom(earlier.Arrival, this.Rank, this.VisualEffects);
    }

    /// <summary>Applies an equipment broadcast: visible gear, power and a positive max health.</summary>
    public void ApplyEquipment(EntityEquipmentChanged pkt)
    {
        this.Outfit = FigureOutfit.Of(pkt);
        this.Power = HeroVitals.AtLeast(pkt.Power);
        if (pkt.MaxHealth > 0f)
        {
            this.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
        }
    }

    /// <summary>Takes an announced attack phase and faces where it is aimed; <see langword="false"/> when it only says the aim again.</summary>
    /// <param name="pkt">The attack phase for this figure.</param>
    /// <param name="tickRate">Server ticks per second.</param>
    public bool ApplyAttackPhase(EntityAttackPhase pkt, ushort tickRate)
    {
        if (pkt.Phase != AttackPhase.None && AnnouncedAttack.DirectionOf(pkt) is Vector2 direction)
        {
            this.FacingDir = direction;
        }

        return this.Attack.Announce(pkt, tickRate, this.Position, this.FacingDir);
    }

    /// <summary>
    /// Applies this figure's row of a delta batch (columns shorter than <paramref name="index"/> are skipped), turns to face
    /// a fast enough velocity, and records an interpolation snapshot at <paramref name="snapshotTime"/>.
    /// </summary>
    /// <param name="pkt">The delta batch.</param>
    /// <param name="index">This figure's row in the batch columns.</param>
    /// <param name="snapshotTime">Server time of the batch, in seconds.</param>
    public void ApplyDelta(EntityDeltaBatch pkt, int index, double snapshotTime)
    {
        ReadOnlySpan<float> posX = pkt.PositionsX.Span;
        ReadOnlySpan<float> posY = pkt.PositionsY.Span;
        if (index < posX.Length && index < posY.Length)
        {
            this.Position = new Vector2(posX[index], posY[index]);
        }

        ReadOnlySpan<float> velX = pkt.VelocitiesX.Span;
        ReadOnlySpan<float> velY = pkt.VelocitiesY.Span;
        if (index < velX.Length && index < velY.Length)
        {
            this.Velocity = new Vector2(velX[index], velY[index]);
            if (this.Velocity.LengthSquared() > 4f)
            {
                this.FacingDir = Vector2.Normalize(this.Velocity);
            }
        }

        ReadOnlySpan<float> healths = pkt.CurrentHealths.Span;
        if (index < healths.Length && this.Death.Hears(healths[index], snapshotTime))
        {
            this.CurrentHealth = healths[index];
        }

        ReadOnlySpan<float> jumpHeights = pkt.JumpHeights.Span;
        if (index < jumpHeights.Length)
        {
            this.JumpHeight = jumpHeights[index];
        }

        ReadOnlySpan<ushort> visualEffects = pkt.VisualEffects.Span;
        if (index < visualEffects.Length)
        {
            this.VisualEffects = (ActorVisualEffectMask)visualEffects[index];
            this.Arrival.Told(this.Rank, this.VisualEffects);
        }

        _ = this.Interpolation.PushSnapshot(new TransformSnapshot(
            snapshotTime,
            this.Position,
            this.Velocity,
            Rotation: 0f,
            JumpHeight: this.JumpHeight));
    }

    /// <summary>Faces <paramref name="point"/>, unless it is no place or where the figure stands.</summary>
    public void TurnTowards(Vector2 point)
    {
        Vector2 toward = point - this.Position;
        if (float.IsFinite(toward.X) && float.IsFinite(toward.Y) && toward.LengthSquared() > 1e-4f)
        {
            this.FacingDir = Vector2.Normalize(toward);
        }
    }

    /// <summary>Starts a swing or an act.</summary>
    /// <param name="kind">Action kind.</param>
    /// <param name="impactDistance">How far along the facing a ground skill lands.</param>
    /// <param name="itemId">The item of an act.</param>
    /// <param name="silent">Whether the act is seen and not heard.</param>
    public void Swing(ActionAnimationKind kind, float impactDistance = 0f, ushort itemId = 0, bool silent = false)
    {
        this.Action.Start(kind);
        this.ImpactDistance = impactDistance;
        this.ActItemId = itemId;
        this.SilentAct = silent;
    }

    /// <summary>Takes what is told of its cast.</summary>
    public void SeeCast(AnglerSeen pkt) => this.Cast = this.Cast.Told(pkt.Cast, pkt.TileX, pkt.TileY, pkt.ItemId);

    /// <summary>Takes the health a hit left.</summary>
    public void Wound(float remainingHealth) => this.CurrentHealth = remainingHealth;

    public void Flash() => this.HitFlashTimer = HurtWindow.Seconds;

    /// <summary>Takes a lethal hit that arrived at <paramref name="serverTime"/>.</summary>
    public void Die(double serverTime)
    {
        this.Death.At(serverTime);
        this.CurrentHealth = 0f;
    }

    /// <summary>Takes one frame.</summary>
    public void Advance(float seconds)
    {
        this.SpawnAgeSeconds += seconds;
        this.Arrival.Advance(seconds);
        bool walking = ActorGait.IsDrawnWalking(this.Velocity);
        this.Cast = (walking ? this.Cast.Walked() : this.Cast).Aged(seconds);
        this.Action.Advance(seconds, walking);
        this.Attack.Advance(seconds);
        if (this.HitFlashTimer > 0f)
        {
            this.HitFlashTimer = MathF.Max(0f, this.HitFlashTimer - seconds);
        }

        if (this.LootProtectionRemaining > 0f)
        {
            this.LootProtectionRemaining = MathF.Max(0f, this.LootProtectionRemaining - seconds);
        }
    }
}
