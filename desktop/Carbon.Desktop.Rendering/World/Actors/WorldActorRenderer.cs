// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Renders local and remote vector-rigged actors, slow trails, and action VFX ribbons within the Y-sorted world pass (SRP).
/// Delegates clip resolution to <see cref="ActorClipResolver"/>, projectiles to <see cref="ProjectileRenderer"/>,
/// ground loot to <see cref="LootDropRenderer"/>, and shadows/rest motes to <see cref="ActorFeedbackRenderer"/>.
/// </summary>
internal sealed class WorldActorRenderer(IVectorArtLibrary? art, LootDropTracker loot)
{
    private readonly JumpDustVfx _jumpDust = new();
    private readonly DyingMonsterPresenter _dyingMonsters = new();
    private readonly ActorAnimationTracker _animStates = new();
    private readonly JumpMotionTracker _jumpMotion = new();
    private LocalActorPresenter? _local;
    private readonly BoatChoreography _boats = new();
    private MountChoreography? _mounts;
    private RemoteActorPresenter? _remote;

    private MountChoreography Mounts => _mounts ??= new MountChoreography(art, _animStates);

    private LocalActorPresenter Local => _local ??= new LocalActorPresenter(art, _animStates, _jumpMotion, _jumpDust, this.Mounts, _boats);

    private RemoteActorPresenter Remote => _remote ??= new RemoteActorPresenter(art, _animStates, _jumpMotion, _jumpDust, loot, this.Mounts, _boats);

    /// <summary>Advances transient ground jump particles and drops animation state of actors that left view, once per render frame.</summary>
    public void BeginFrame(float dt, float animTime)
    {
        _jumpDust.Update(dt);
        _animStates.Prune(animTime);
    }

    /// <summary>
    /// Draws the wakes on the water, under every actor. The boats prepared after this call count as near or far from
    /// <paramref name="viewer"/>.
    /// </summary>
    public void DrawWakes(GeometryBatch batch, Vector2 viewer, ImpactFeelOptions feel, float animTime)
    {
        _boats.Wake.Viewer = viewer;
        if (batch.MinLineThickness > 0f)
        {
            BoatWakePainter.Draw(batch, _boats.Wake, animTime, feel.ReduceMotion);
        }
    }

    /// <summary>Draws active takeoff and landing dust rings and puffs on the ground plane.</summary>
    public void DrawJumpDust(GeometryBatch batch) => _jumpDust.Draw(batch);

    /// <summary>Takes this frame's collapsing monsters (see <see cref="DyingMonsterPresenter"/>) and returns how many.</summary>
    public int CollectDyingMonsters(IWorldDyingMonsterView dying, float animTime) =>
        art is null ? 0 : _dyingMonsters.Collect(dying, _jumpDust, animTime);

    /// <summary>Gets where collected monster <paramref name="index"/> touches the ground, for depth sorting.</summary>
    public float DyingMonsterFootY(int index) => _dyingMonsters.FootOf(index).Y;

    /// <summary>Where collected monster <paramref name="index"/> touches the ground.</summary>
    public Vector2 DyingMonsterFoot(int index) => _dyingMonsters.FootOf(index);

    /// <summary>The network id of collected monster <paramref name="index"/>.</summary>
    public ulong DyingMonsterId(int index) => _dyingMonsters.IdOf(index);

    /// <summary>Draws collected monster <paramref name="index"/> in its place among the Y-sorted actors.</summary>
    public void DrawDyingMonster(GeometryBatch batch, int index)
    {
        if (art is not null)
        {
            _dyingMonsters.Draw(batch, art, index);
        }
    }


    public void DrawLocalEntity(
        GeometryBatch batch,
        IWorldReadModel world,
        Entity entity,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        bool previewDowned,
        bool plain,
        float animTime) =>
        this.Local.Draw(batch, world, entity, impact, feel, previewDowned, plain, animTime);

    /// <summary>Whether the own character lies down: on the death screen, or fallen in a rift, which shows none (ADR-106).</summary>
    internal static bool IsLocalFallen(IWorldReadModel world) => world.LocalDeath is not null || world.Rift.IsSelfDown;

    public void DrawRemoteEntity(
        GeometryBatch batch,
        IWorldReadModel world,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        List<PointLight> lights,
        float animTime,
        bool plain,
        bool isNight) =>
        this.Remote.Draw(batch, world, in remote, impact, feel, lights, animTime, plain, isNight);

    public static void DrawActionTrails(GeometryBatch batch, IWorldTerrainView terrain, IWorldCombatView combat, Vector2 playerPos)
    {
        ActionState activeAction = combat.CurrentAction;
        if (activeAction.IsActive)
        {
            if (ActorClipResolver.ReleaseVfxProgress(activeAction.Kind, activeAction.ComboStep, activeAction.Progress) is float localVfx)
            {
                ActionVfxRenderer.DrawActionTrail(
                    batch,
                    playerPos,
                    activeAction.Kind,
                    activeAction.AimDirection,
                    localVfx,
                    activeAction.ComboStep,
                    activeAction.EquippedItemId,
                    activeAction.ImpactDistance);
            }
        }
        else if (combat.AttackSwingTimer > 0f)
        {
            ActionVfxRenderer.DrawActionTrail(
                batch,
                playerPos,
                ActionAnimationKind.SwordSlash,
                combat.LastAttackDirection,
                1f - Math.Clamp(combat.AttackSwingTimer / 0.24f, 0f, 1f),
                0);
        }

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.AttackAnimRemaining > 0f)
            {
                float rProg = 1f - Math.Clamp(r.AttackAnimRemaining / MathF.Max(0.05f, r.AttackAnimDuration), 0f, 1f);
                ActionAnimationKind remoteKind = r.ActiveActionKind != ActionAnimationKind.None
                    ? r.ActiveActionKind
                    : (r.Kind == EntityKind.Player ? ActionAnimationKind.SwordSlash : ActionAnimationKind.MonsterStrike);
                if (ActorClipResolver.ReleaseVfxProgress(remoteKind, r.ComboStep, rProg) is float remoteVfx)
                {
                    ActionVfxRenderer.DrawActionTrail(
                        batch,
                        r.Position,
                        remoteKind,
                        r.FacingDirection,
                        remoteVfx,
                        r.ComboStep,
                        r.EquippedWeaponId,
                        r.ImpactDistance);
                }
            }
        }
    }

    public static string? SwimClip(SwimState state) => ActorClipResolver.SwimClip(state);

    public static string? RestClip(RestMode mode) => ActorClipResolver.RestClip(mode);

    public static string ResolveCharacterClip(CompiledVectorRig? rig, ActionState action, float attackSwingTimer, bool moving) =>
        ActorClipResolver.ResolveCharacterClip(rig, action, attackSwingTimer, moving);

    public static float? ReleaseVfxProgress(ActionAnimationKind kind, byte comboStep, float progress) =>
        ActorClipResolver.ReleaseVfxProgress(kind, comboStep, progress);

    public static ActionState ShownAction(ActionState action, ImpactPresenter impact) =>
        ActorClipResolver.ShownAction(action, impact);

    public static Vector2 AttackLean(in ActionState action) => ActorClipResolver.AttackLean(in action);

    internal static RigOverlay StillOverlay(ImpactFeelOptions feel) =>
        feel.ReduceFlashes || feel.ReduceMotion ? RigOverlay.Still : RigOverlay.None;

    /// <summary>Gets the time an idle clip is sampled at: held on its first pose with reduced motion.</summary>
    internal static float IdleTime(ImpactFeelOptions feel, string clip, float time) =>
        feel.ReduceMotion && clip == "idle" ? 0f : time;

    /// <summary>Resolves whether the local player is slowed and their active status-effect visual mask in a single pass (ADR-029).</summary>
    internal static (bool IsSlowed, ActorVisualEffectMask VisualEffects) ResolveLocalStatusVisuals(IWorldCombatView world)
    {
        bool slowed = false;
        ActorVisualEffectMask mask = ActorVisualEffectMask.None;
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (world.StatusEffectDefinitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                if (def.MoveSpeedMultiplier < 1f)
                {
                    slowed = true;
                }

                mask |= def.VisualMask;
            }
        }

        return (slowed, mask);
    }

    /// <summary>Gets a remote player's replicated armour forge levels and glows (ADR-055).</summary>
    internal static ArmorVfx ArmorFxOf(in RemoteEntityView remote) => remote.ArmorFx;

    internal static byte ArmorLevel(ReadOnlySpan<ItemSlot> slots, int index) =>
        index < slots.Length ? slots[index].UpgradeLevel : (byte)0;

    internal static byte ArmorGlow(EnchantmentCatalog enchants, ReadOnlySpan<ItemSlot> slots, int index) =>
        index < slots.Length ? enchants.GetGlow(slots[index].Enchantments).Pack() : (byte)0;
}
