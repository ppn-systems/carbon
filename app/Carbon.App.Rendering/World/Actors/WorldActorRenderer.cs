// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Motion;
using Carbon.App.Rendering.World.Actors.Mounts;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Boats;
using Carbon.App.Rendering.World.Fishing.Painters;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Shots;
using Carbon.App.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>
/// Renders local and remote vector-rigged actors, slow trails, and action VFX ribbons within the Y-sorted world pass (SRP).
/// Delegates clip resolution to <see cref="ActorClipResolver"/>, projectiles to <see cref="ProjectileRenderer"/>,
/// ground loot to <see cref="LootDropRenderer"/>, and shadows/rest motes to <see cref="ActorFeedbackRenderer"/>.
/// </summary>
internal sealed class WorldActorRenderer(IVectorArtLibrary? art, LootDropTracker loot)
{
    private readonly JumpDustVfx _jumpDust = new();
    private readonly ActContactEffects _acts = new(art);
    private readonly FigureAnimator _motion = new();
    private readonly BodySigns _signs = new();
    private readonly JumpMotionTracker _jumpMotion = new();
    private readonly FlightCloudPainter _cloudPainter = new();
    private DyingMonsterPresenter? _dyingMonsters;
    private LocalActorPresenter? _local;
    private readonly BoatChoreography _boats = new();
    private MountChoreography? _mounts;
    private MonsterSpectacle? _spectacle;
    private RemoteActorPresenter? _remote;
    private RemoteLootPresenter? _loot;

    /// <summary>How the animals under riders stand.</summary>
    public MountChoreography Mounts => _mounts ??= new MountChoreography(art, _motion);

    /// <summary>Who flies, and where their clouds are.</summary>
    public FlightClouds Clouds { get; } = new();

    private LocalActorPresenter Local => _local ??= new LocalActorPresenter(art, _motion, this.Jumps, this.CloudRides, this.Mounts, _boats, _acts, _signs);

    private RemoteActorPresenter Remote => _remote ??= new RemoteActorPresenter(
        art, _signs, new RemoteFigurePresenter(art, _motion, this.Jumps, this.CloudRides, new PlayerCarriers(this.Mounts, _boats), _acts, this.Spectacle, _signs));

    private JumpTrack Jumps => new(_jumpMotion, _jumpDust);

    private CloudTrack CloudRides => new(this.Clouds, _cloudPainter);

    private RemoteLootPresenter Loot => _loot ??= new RemoteLootPresenter(art, loot);

    /// <summary>The arrivals and phases of the monsters in view.</summary>
    public MonsterSpectacle Spectacle => _spectacle ??= new MonsterSpectacle(art);

    /// <summary>Advances transient ground jump particles and drops animation state of actors that left view, once per render frame.</summary>
    public void BeginFrame(float dt, float animTime, in WindField wind, bool plain = false)
    {
        _boats.Wind = wind;
        _motion.Wind = plain ? wind.Sheltered : wind; // on Low a cape hangs as it falls
        _local?.ForgetCatch();
        _jumpDust.Update(dt);
        _acts.Update(dt);
        _signs.Advance(dt);
        _motion.Prune(animTime);
        _mounts?.Prune(animTime);
        this.Clouds.Prune(animTime);
    }

    /// <summary>
    /// Draws the wakes on the water, under every actor. The boats prepared after this call count as near or far from
    /// <paramref name="viewer"/>.
    /// </summary>
    public void DrawWakes(GeometryBatch batch, ChunkWorld2D world, Vector2 viewer, ImpactFeelOptions feel, float animTime)
    {
        _boats.Wake.Viewer = viewer;
        if (batch.MinLineThickness > 0f)
        {
            BoatWakePainter.Draw(batch, _boats.Wake, world, animTime, feel.ReduceMotion);
        }
    }

    /// <summary>Draws active takeoff and landing dust rings and puffs on the ground plane.</summary>
    public void DrawJumpDust(GeometryBatch batch) => _jumpDust.Draw(batch);

    /// <summary>Draws the chips, clods and drops of the acts, over the figures.</summary>
    public void DrawActCells(GeometryBatch batch, RoofCover? cover) => _acts.Draw(batch, cover);

    /// <summary>The monsters that are dying.</summary>
    public DyingMonsterPresenter Dying => _dyingMonsters ??= new DyingMonsterPresenter(art, _motion, _jumpDust);

    /// <summary>Gets the plate of the catch the hero holds up in this frame, or <see langword="null"/>.</summary>
    public CatchCard? LocalCatch => _local?.Catch;

    public void DrawLocalEntity(
        GeometryBatch batch,
        in FigureViews views,
        in HeroViews own,
        ITravelSession travel,
        Entity entity,
        ImpactPresenter impact,
        in DrawMoment moment) =>
        this.Local.Draw(batch, in views, in own, travel, entity, impact, in moment);

    /// <summary>Whether the own character lies down: on the death screen, or fallen in a rift, which shows none (ADR-106).</summary>
    internal static bool IsLocalFallen(in HeroViews own) => own.Combat.Death.View is not null || own.Rift.View.IsSelfDown;

    /// <summary>Gets where the head of the remote figure drawn last carries a hat, or <see langword="null"/>.</summary>
    public Vector2? RemoteHeadSeat => _remote?.HeadSeat;

    public void DrawRemoteEntity(
        GeometryBatch batch,
        in FigureViews views,
        IWorldCombatView combat,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        List<PointLight> lights,
        in DrawMoment moment)
    {
        if (remote.Kind == EntityKind.LootDrop)
        {
            _remote?.ForgetHeadSeat();
            this.Loot.Draw(batch, views.Inventory.Items.Rules, in remote, lights, moment.Feel, moment.Plain, moment.Time);
            return;
        }

        this.Remote.Draw(batch, in views, combat, in remote, impact, lights, in moment);
    }

    public static void DrawActionTrails(GeometryBatch batch, IWorldTerrainView terrain, IWorldCombatView combat, Vector2 playerPos, bool reduceMotion, bool reduceFlashes = false)
    {
        ActionState activeAction = combat.Pose.Action;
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
                    activeAction.ImpactDistance,
                    reduceMotion,
                    reduceFlashes);
            }
        }
        else if (combat.Pose.SwingTimer > 0f)
        {
            ActionVfxRenderer.DrawActionTrail(
                batch,
                playerPos,
                ActionAnimationKind.SwordSlash,
                combat.Pose.AimDirection,
                1f - Math.Clamp(combat.Pose.SwingTimer / 0.24f, 0f, 1f),
                0,
                reduceMotion: reduceMotion);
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
                        r.ImpactDistance,
                        reduceMotion,
                        reduceFlashes);
                }
            }
        }
    }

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
