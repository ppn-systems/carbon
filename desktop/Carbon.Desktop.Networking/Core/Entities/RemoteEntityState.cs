// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Core.Companions;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// One replicated figure (another player, a monster, a villager, a pet or ground loot): who it is, what it wears, where it
/// stands and its health. What it does it keeps in parts of its own, and it takes a frame by itself.
/// </summary>
internal sealed class RemoteEntityState
{
    private RowTick _rowTick;

    public ulong NetworkId { get; private init; }
    public EntityKind Kind { get; private init; }
    public ushort ArchetypeId { get; private init; }
    public MonsterRank Rank { get; private init; }
    public CharacterLook Look { get; private init; }
    public string Name { get; private init; } = string.Empty;
    public string? NameKey { get; private init; }
    /// <summary>Gets whether this shot can hurt the own hero, as the server said.</summary>
    public bool IsHostile { get; private init; }

    public float Radius { get; private init; }
    public int LootCount { get; private init; }
    public LootCurrency LootCurrency { get; private init; }
    public ulong LootOwnerNetworkId { get; private init; }
    public ushort Level { get; private init; }

    /// <summary>Gets where it stands and how it moves.</summary>
    public FigureMotion Motion { get; private init; } = null!;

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

    /// <summary>Gets how this player rests.</summary>
    public RestPosture Rest { get; private set; } = new();

    /// <summary>Gets whether the act shown is one that is not heard.</summary>
    public bool SilentAct { get; private set; }

    public AnnouncedAttack Attack { get; } = new();
    public FigureDeath Death { get; } = new();
    public FigureArrival Arrival { get; private init; } = new(float.PositiveInfinity);
    /// <summary>Gets what a villager's eyes are on; <see langword="null"/> for every other figure.</summary>
    public VillagerRegard? Regard { get; private init; }

    /// <summary>Gets how a pet has been standing; <see langword="null"/> for every other figure.</summary>
    public PetRepose? Repose { get; private init; }

    public static RemoteEntityState FromSpawn(EntityEnteredViewEvent pkt, string? nameKey) => new()
    {
        NetworkId = pkt.NetworkId,
        Kind = pkt.Kind,
        ArchetypeId = pkt.ArchetypeId,
        Rank = pkt.MonsterRank <= MonsterRank.Boss ? pkt.MonsterRank : MonsterRank.Normal,
        Regard = pkt.Kind == EntityKind.Npc ? new VillagerRegard(pkt.NetworkId) : null,
        Repose = pkt.Kind == EntityKind.Pet ? new PetRepose() : null,
        Look = CharacterLook.TryCreate(pkt.RaceId, pkt.BodyType, pkt.AppearanceOptions, out CharacterLook look) ? look : default,
        Name = pkt.Name,
        NameKey = nameKey,
        Motion = new FigureMotion(new Vector2(pkt.PositionX, pkt.PositionY), new Vector2(pkt.VelocityX, pkt.VelocityY)),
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
        IsHostile = pkt.IsHostile,
        LootOwnerNetworkId = pkt.LootOwnerNetworkId,
        LootProtectionRemaining = pkt.LootProtectionMs / 1000f,
    };

    /// <summary>Takes the place of <paramref name="earlier"/>, the same figure told again: its age, facing and cast stay.</summary>
    public void TakeOver(RemoteEntityState earlier)
    {
        this.SpawnAgeSeconds = earlier.SpawnAgeSeconds;
        this.Motion.Face(earlier.Motion.FacingDir);
        _rowTick = earlier._rowTick;
        this.Cast = earlier.Cast;
        this.Rest = earlier.Rest;
        this.Arrival.GoOnFrom(earlier.Arrival, this.Rank, this.VisualEffects);
    }

    /// <summary>Applies an equipment broadcast: visible gear, power and a positive max health.</summary>
    public void ApplyEquipment(EntityEquipmentChangedEvent pkt)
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
    public bool ApplyAttackPhase(EntityAttackPhaseEvent pkt, ushort tickRate)
    {
        if (pkt.Phase != AttackPhase.None && AnnouncedAttack.DirectionOf(pkt) is Vector2 direction)
        {
            this.Motion.Face(direction);
        }

        return this.Attack.Announce(pkt, tickRate, this.Motion.Position, this.Motion.FacingDir);
    }

    /// <summary>
    /// Applies this figure's row of a delta batch (columns shorter than <paramref name="index"/> are skipped) and records a
    /// point of its path at <paramref name="snapshotTime"/>. A row older than the last one taken changes nothing.
    /// </summary>
    /// <param name="pkt">The delta batch.</param>
    /// <param name="index">This figure's row in the batch columns.</param>
    /// <param name="snapshotTime">Server time of the batch, in seconds.</param>
    public void ApplyDelta(EntityDeltaBatchEvent pkt, int index, double snapshotTime)
    {
        if (!_rowTick.Takes(pkt.ServerTick))
        {
            return;
        }

        this.Motion.Take(pkt, index);
        ReadOnlySpan<float> healths = pkt.CurrentHealths.Span;
        if (index < healths.Length && this.Death.Hears(healths[index], snapshotTime))
        {
            this.CurrentHealth = healths[index];
        }

        ReadOnlySpan<ushort> visualEffects = pkt.VisualEffects.Span;
        if (index < visualEffects.Length)
        {
            this.VisualEffects = (ActorVisualEffectMask)visualEffects[index];
            this.Arrival.Told(this.Rank, this.VisualEffects);
        }

        this.Motion.Record(snapshotTime);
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
    public void SeeCast(AnglerSeenEvent pkt) => this.Cast = this.Cast.Told(pkt.Cast, pkt.TileX, pkt.TileY, pkt.ItemId, pkt.Size);

    /// <summary>Takes the health a hit left.</summary>
    public void Wound(float remainingHealth) => this.CurrentHealth = remainingHealth;

    public void Flash() => this.HitFlashTimer = HurtWindow.Seconds;

    /// <summary>Takes a lethal hit that arrived at <paramref name="serverTime"/>.</summary>
    public void Die(double serverTime)
    {
        this.Death.At(serverTime);
        this.CurrentHealth = 0f;
    }

    /// <summary>Takes one frame; <paramref name="still"/> is reduced motion.</summary>
    public void Advance(float seconds, bool still = false)
    {
        this.SpawnAgeSeconds += seconds;
        this.Arrival.Advance(seconds);
        bool walking = ActorGait.IsDrawnWalking(this.Motion.Velocity);
        this.Cast = (walking ? this.Cast.Walked() : this.Cast).Aged(seconds);
        this.Action.Advance(seconds, walking);
        this.Rest.Advance(seconds, walking, still);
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
