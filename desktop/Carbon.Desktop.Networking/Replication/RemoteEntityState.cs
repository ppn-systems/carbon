// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Client-side state of one replicated entity (another player, a monster, an NPC or ground loot): what it looks like,
/// where it is, and the attack it is playing. It applies the server's broadcasts for itself and sanitises their input;
/// the session routes packets to it and owns the collection (audit round 2, SRP-1 / OOP).
/// </summary>
internal sealed class RemoteEntityState
{
    public ulong NetworkId { get; init; }
    public EntityKind Kind { get; init; }
    public ushort ArchetypeId { get; init; }
    public MonsterRank Rank { get; init; }
    public CharacterLook Look { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? NameKey { get; init; }
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }
    public Vector2 FacingDir { get; set; } = new(0f, 1f);
    public float JumpHeight { get; set; }

    /// <summary>Gets what a villager's eyes are on; <see langword="null"/> for every other entity.</summary>
    public VillagerRegard? Regard { get; init; }

    /// <summary>Gets how a pet has been standing; <see langword="null"/> for every other entity.</summary>
    public PetRepose? Repose { get; init; }
    public float AttackAnimTimer { get; set; }

    public float AttackAnimDuration { get; set; } = 0.30f;
    public float HitFlashTimer { get; set; }
    /// <summary>Seconds since this entity first entered the Area of Interest (preserved across re-entry updates).</summary>
    public float SpawnAgeSeconds { get; set; }

    /// <summary>The age of the arrival being played (see <see cref="ArrivalClock"/>).</summary>
    public float ArrivalSeconds { get; set; } = float.PositiveInfinity;

    /// <summary>The frames' own age of the arrival while a capture holds it; negative until it does.</summary>
    public float HeldArrivalSeconds { get; set; } = -1f;
    public float Radius { get; init; }
    public float CurrentHealth { get; set; }
    public float MaxHealth { get; set; }
    /// <summary>Latched once a lethal hit arrives so stale in-flight deltas cannot restore health before despawn.</summary>
    public bool IsKilled { get; set; }
    public ushort EquippedHeadId { get; set; }
    public ushort EquippedChestId { get; set; }
    public ushort EquippedLegsId { get; set; }
    public ushort EquippedFeetId { get; set; }
    public ushort EquippedWeaponId { get; set; }
    public ushort Level { get; set; } = 1;
    public ulong Power { get; set; } = 100UL;
    public int LootCount { get; init; }
    public byte WeaponUpgradeLevel { get; set; }

    /// <summary>Gets or sets the enchant line count of the equipped weapon or loot drop (ADR-052).</summary>
    public byte WeaponEnchantLines { get; set; }

    /// <summary>Gets or sets the forge level and enchant glow of each worn armour piece (ADR-055).</summary>
    public ArmorVfx ArmorFx { get; set; }

    /// <summary>Gets or sets the replicated status effects and rare spawn traits (ADR-067).</summary>
    public ActorVisualEffectMask VisualEffects { get; set; }
    public LootCurrency LootCurrency { get; init; }
    public ulong LootOwnerNetworkId { get; init; }
    public float LootProtectionRemaining { get; set; }
    public ActionAnimationKind ActiveActionKind { get; set; }
    public AttackKind AttackKind { get; set; }
    public AttackPhase AttackPhase { get; set; }
    public float AttackPhaseElapsed { get; set; }
    public float AttackPhaseDuration { get; set; }

    /// <summary>Gets or sets how long ago the running attack struck; <see langword="null"/> before it has.</summary>
    public float? AttackStrikeSeconds { get; set; }
    public Vector2 AttackTarget { get; set; }
    public Vector2 AttackDirection { get; set; }
    public float AttackAreaRadius { get; set; }
    public float AttackHalfAngle { get; set; }
    public AttackAreaShape AttackShape { get; set; }
    public byte AttackVisualVfxId { get; set; }
    public byte ComboStep { get; set; }

    /// <summary>Gets or sets how far along the facing the running ground skill lands; 0 for any other swing.</summary>
    public float ImpactDistance { get; set; }

    /// <summary>Gets or sets the item of the running act; 0 for any other swing.</summary>
    public ushort ActItemId { get; set; }
    public SnapshotInterpolationBuffer Interpolation { get; } = new(16);

    private AttackComboCounter _combo;

    /// <summary>The running action's strokes and end; a field, so that it advances in place.</summary>
    public ActRun Run;

    /// <summary>Starts a swing or act animation of <paramref name="kind"/>.</summary>
    /// <param name="kind">Action kind.</param>
    /// <param name="nowSeconds">Monotonic client time, for the combo step.</param>
    public void StartSwing(ActionAnimationKind kind, float nowSeconds)
    {
        this.ComboStep = _combo.Next(kind, nowSeconds);
        this.ActiveActionKind = kind;
        this.ImpactDistance = 0f;
        this.ActItemId = 0;
        this.AttackAnimDuration = ActionDurations.Seconds(kind, this.ComboStep);
        this.AttackAnimTimer = this.AttackAnimDuration;
        this.Run = ActRun.Of(kind);
    }

    private static ArmorVfx ArmorFxOf(byte headLevel, byte headGlow, byte chestLevel, byte chestGlow, byte legsLevel, byte legsGlow, byte feetLevel, byte feetGlow) =>
        new(headLevel, headGlow, chestLevel, chestGlow, legsLevel, legsGlow, feetLevel, feetGlow);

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
        EquippedHeadId = pkt.EquippedHeadId,
        EquippedChestId = pkt.EquippedChestId,
        EquippedLegsId = pkt.EquippedLegsId,
        EquippedFeetId = pkt.EquippedFeetId,
        EquippedWeaponId = pkt.EquippedWeaponId,
        Level = Math.Max((ushort)1, pkt.Level),
        Power = Math.Max(100UL, pkt.Power),
        LootCount = pkt.LootCount,
        WeaponUpgradeLevel = pkt.WeaponUpgradeLevel,
        WeaponEnchantLines = pkt.WeaponEnchantLines,
        ArmorFx = ArmorFxOf(pkt.HeadUpgradeLevel, pkt.HeadEnchantGlow, pkt.ChestUpgradeLevel, pkt.ChestEnchantGlow, pkt.LegsUpgradeLevel, pkt.LegsEnchantGlow, pkt.FeetUpgradeLevel, pkt.FeetEnchantGlow),
        VisualEffects = (ActorVisualEffectMask)pkt.VisualEffects,
        ArrivalSeconds = ArrivalClock.Start((ActorVisualEffectMask)pkt.VisualEffects),
        LootCurrency = pkt.LootCurrency,
        LootOwnerNetworkId = pkt.LootOwnerNetworkId,
        LootProtectionRemaining = pkt.LootProtectionMs / 1000f,
    };

    /// <summary>Applies an equipment broadcast: visible gear, weapon upgrade, level (at least 1) and a positive max health.</summary>
    /// <param name="pkt">The broadcast for this entity.</param>
    public void ApplyEquipment(EntityEquipmentChanged pkt)
    {
        this.EquippedHeadId = pkt.EquippedHeadId;
        this.EquippedChestId = pkt.EquippedChestId;
        this.EquippedLegsId = pkt.EquippedLegsId;
        this.EquippedFeetId = pkt.EquippedFeetId;
        this.EquippedWeaponId = pkt.EquippedWeaponId;
        this.WeaponUpgradeLevel = pkt.WeaponUpgradeLevel;
        this.WeaponEnchantLines = pkt.WeaponEnchantLines;
        this.ArmorFx = ArmorFxOf(pkt.HeadUpgradeLevel, pkt.HeadEnchantGlow, pkt.ChestUpgradeLevel, pkt.ChestEnchantGlow, pkt.LegsUpgradeLevel, pkt.LegsEnchantGlow, pkt.FeetUpgradeLevel, pkt.FeetEnchantGlow);
        this.Power = Math.Max(100UL, pkt.Power);
        if (pkt.MaxHealth > 0f)
        {
            this.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
        }
    }

    /// <summary>
    /// Starts an attack phase from the server: faces a finite, non-zero direction, clamps the phase, area and arc, and falls
    /// back to the entity's position and facing for non-finite input.
    /// </summary>
    /// <param name="pkt">The attack phase for this entity.</param>
    /// <param name="tickRate">Server ticks per second (0 is treated as 1).</param>
    public void ApplyAttackPhase(EntityAttackPhase pkt, ushort tickRate)
    {
        Vector2 dir = new(pkt.DirectionX, pkt.DirectionY);
        bool finiteDir = float.IsFinite(dir.X) && float.IsFinite(dir.Y) && dir.LengthSquared() > 1e-4f;
        if (finiteDir && pkt.Phase != AttackPhase.None)
        {
            this.FacingDir = Vector2.Normalize(dir);
        }

        // A phase that follows one already shown starts from its beginning: Progress counts through the whole attack.
        bool followsOn = this.AttackPhase != AttackPhase.None && pkt.Phase > this.AttackPhase;

        this.AttackKind = pkt.AttackKind;
        this.AttackPhase = pkt.Phase > AttackPhase.Recovery ? AttackPhase.None : pkt.Phase;
        this.AttackPhaseDuration = pkt.PhaseDurationTicks / (float)Math.Max((ushort)1, tickRate);

        // A phase that was already under way when it was sent starts the local clock there, so the telegraph lines up
        // with the server's (ADR-013 D2).
        this.AttackPhaseElapsed = !followsOn && float.IsFinite(pkt.Progress) ? Math.Clamp(pkt.Progress, 0f, 1f) * this.AttackPhaseDuration : 0f;

        // The strike is timed from here on by itself: its phase may be over after a single tick.
        this.AttackStrikeSeconds = this.AttackPhase switch
        {
            AttackPhase.Active => this.AttackPhaseElapsed,
            AttackPhase.Windup or AttackPhase.Travel => null,
            AttackPhase.None or AttackPhase.Recovery or _ => this.AttackStrikeSeconds,
        };
        this.AttackTarget = float.IsFinite(pkt.TargetX) && float.IsFinite(pkt.TargetY)
            ? new Vector2(pkt.TargetX, pkt.TargetY)
            : this.Position;
        this.AttackDirection = finiteDir ? Vector2.Normalize(dir) : this.FacingDir;
        this.AttackAreaRadius = float.IsFinite(pkt.AreaRadius) ? Math.Clamp(pkt.AreaRadius, 0f, 512f) : 0f;
        this.AttackHalfAngle = float.IsFinite(pkt.HalfAngleRadians) ? Math.Clamp(pkt.HalfAngleRadians, 0f, MathF.PI) : 0f;
        this.AttackShape = pkt.Shape;
        this.AttackVisualVfxId = pkt.VisualVfxId;
    }

    /// <summary>
    /// Applies this entity's row of a delta batch (columns shorter than <paramref name="index"/> are skipped), turns to face
    /// a fast enough velocity, and records an interpolation snapshot at <paramref name="snapshotTime"/>.
    /// </summary>
    /// <param name="pkt">The delta batch.</param>
    /// <param name="index">This entity's row in the batch columns.</param>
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
        if (!this.IsKilled && index < healths.Length)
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
            this.ArrivalSeconds = ArrivalClock.Told(this.ArrivalSeconds, this.Rank, this.VisualEffects);
        }

        _ = this.Interpolation.PushSnapshot(new TransformSnapshot(
            snapshotTime,
            this.Position,
            this.Velocity,
            Rotation: 0f,
            JumpHeight: this.JumpHeight));
    }

    public AttackPhaseView BuildAttackView() => new(
        this.AttackKind,
        this.AttackPhase,
        this.AttackPhaseDuration > 0f ? Math.Clamp(this.AttackPhaseElapsed / this.AttackPhaseDuration, 0f, 1f) : 1f,
        this.AttackTarget,
        this.AttackDirection,
        this.AttackAreaRadius,
        this.AttackHalfAngle,
        this.AttackShape,
        this.AttackVisualVfxId,
        this.AttackPhaseDuration,
        this.AttackStrikeSeconds);
}
