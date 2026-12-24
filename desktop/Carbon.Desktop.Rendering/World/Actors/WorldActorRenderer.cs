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
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Terrain;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Renders local and remote vector-rigged actors, slow trails, and action VFX ribbons within the Y-sorted world pass (SRP).
/// Delegates clip resolution to <see cref="ActorClipResolver"/>, projectiles to <see cref="ProjectileRenderer"/>,
/// ground loot to <see cref="LootDropRenderer"/>, and shadows/rest motes to <see cref="ActorFeedbackRenderer"/>.
/// </summary>
internal sealed class WorldActorRenderer(IVectorArtLibrary? art)
{
    private const string DownedClip = "downed";
    private const string WalkClip = "walk";
    private const ulong LocalActorTrackKey = ulong.MaxValue;

    private readonly SlowEffectTrail _slowTrail = new();
    private readonly MonsterEffectTints _monsterTints = new();
    private readonly JumpMotionTracker _jumpMotion = new();
    private readonly JumpDustVfx _jumpDust = new();
    private readonly DyingMonsterPresenter _dyingMonsters = new();
    private readonly ActorAnimationTracker _animStates = new();
    private float _slowTrailTime;

    /// <summary>Advances transient ground jump particles and drops animation state of actors that left view, once per render frame.</summary>
    public void BeginFrame(float dt, float animTime)
    {
        _jumpDust.Update(dt);
        _animStates.Prune(animTime);
    }

    /// <summary>Draws active takeoff and landing dust rings and puffs on the ground plane.</summary>
    public void DrawJumpDust(GeometryBatch batch) => _jumpDust.Draw(batch);

    /// <summary>Takes this frame's collapsing monsters (see <see cref="DyingMonsterPresenter"/>) and returns how many.</summary>
    public int CollectDyingMonsters(IWorldDyingMonsterView dying, float animTime) =>
        art is null ? 0 : _dyingMonsters.Collect(dying, _jumpDust, animTime);

    /// <summary>Gets where collected monster <paramref name="index"/> touches the ground, for depth sorting.</summary>
    public float DyingMonsterFootY(int index) => _dyingMonsters.FootOf(index).Y;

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
        in SunShadow.State sun,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        bool previewDowned,
        float animTime)
    {
        WorldSimulation sim = world.Simulation;
        if (entity != world.LocalPlayer || !sim.Entities.HasTransform(entity) || !sim.Entities.HasCollider(entity))
        {
            return;
        }

        Vector2 entityPos = world.LocalPlayerInterpolatedPosition;
        bool isFlying = world.IsLocalPlayerCreativeFlying;
        float jumpHeight = MathF.Max(0f, world.LocalPlayerJumpHeight);
        float hoverBob = isFlying ? (MathF.Sin(animTime * 3.0f) * 2.0f) : 0f;
        float effectiveJumpHeight = MathF.Max(0f, jumpHeight + hoverBob);
        ref readonly Collider2D col = ref sim.Entities.GetCollider(entity);
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float tileSize = world.ChunkWorld.TileSize;
        Vector2 footPos = new(entityPos.X, entityPos.Y + col.Radius);
        Vector2 jumpOffset = new(0f, -effectiveJumpHeight);
        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out rig, out palette);
        bool fallen = IsLocalFallen(world);
        BoatRenderer.Hull hull = isFlying || fallen
            ? default
            : BoatRenderer.Resolve(world.ChunkWorld, HeldDefinition(world, LocalHeldItemId(world)), entityPos);
        WadingRenderer.Wade wade = isFlying || hull.IsAboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, entityPos, hasRig ? rig!.WorldHeight : 35f, col.Radius);
        (bool isSlowed, ActorVisualEffectMask localVfx) = ResolveLocalStatusVisuals(world);
        _slowTrail.Update(footPos, animTime - _slowTrailTime, isSlowed);
        _slowTrailTime = animTime;
        _slowTrail.Draw(batch, col.Radius * 1.1f);
        if ((localVfx & ActorVisualEffectMask.WarHaste) != 0)
        {
            DrawWarHasteFeet(batch, footPos, col.Radius, animTime);
        }

        if ((localVfx & ActorVisualEffectMask.Slimed) != 0)
        {
            DrawSlimedFeet(batch, footPos, col.Radius, animTime);
        }

        MountRenderer.Breed mount = isFlying || fallen
            ? MountRenderer.Breed.None
            : MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, HeldDefinition(world, LocalHeldItemId(world)), localVfx, entityPos);
        bool riding = mount != MountRenderer.Breed.None;
        ActionState action = ActorClipResolver.ShownAction(world.CurrentAction, impact);
        Vector2 facing = action.IsActive
            ? action.AimDirection
            : (world.LocalFacingDirection.LengthSquared() > 1e-4f ? world.LocalFacingDirection : world.LastAttackDirection);
        Direction8 dir8 = DirectionExtensions.FromVector(facing, Direction8.South);
        bool downed = previewDowned || fallen;
        bool moving = velocity.LengthSquared() > 9f;
        bool eating = !downed && world.LocalPlayerEatProgress >= 0f;
        bool consuming = !downed && action.IsActive && action.Kind == ActionAnimationKind.ConsumeItem;
        string clip = downed ? DownedClip : ActorClipResolver.ResolveCharacterClip(rig, action, world.AttackSwingTimer, moving);
        bool isNorm = downed || action.IsActive || world.AttackSwingTimer > 0f;
        RestMode restMode = downed || wade.IsWading ? RestMode.None : world.LocalPlayerRestMode;
        string? restClip = !isNorm && !moving ? ActorClipResolver.RestClip(restMode) : null;
        if (!isNorm && ActorClipResolver.SwimClip(wade.State) is string swimClip)
        {
            clip = swimClip; // ADR-032: strokes on the surface, a breaststroke under it
        }
        else if (restClip is not null)
        {
            clip = restClip;
        }
        else if (eating && !isNorm && !moving && (rig is null || rig.TryGetAnimation(ActorClipResolver.EatClip, out _)))
        {
            clip = ActorClipResolver.EatClip;
        }
        else if (!isNorm && !isFlying && jumpHeight > 1.5f)
        {
            // Hold steady idle base while airborne so procedural jump tuck replaces foot walk cycling cleanly.
            clip = "idle";
        }

        if (hull.IsAboard)
        {
            clip = isNorm ? clip : "idle"; // a sailor stands; the boat does the moving
        }
        else if (riding)
        {
            clip = isNorm ? clip : "idle"; // a rider sits; the mount does the walking
        }

        bool suppressWade = isFlying || jumpHeight > 2f;
        float gait = riding ? _animStates.Gait(LocalActorTrackKey, velocity, animTime) : 0f;
        if (riding)
        {
            MountRenderer.DrawBehind(batch, footPos + jumpOffset, mount, facing, gait);
        }
        else if (hull.IsAboard)
        {
            BoatRenderer.DrawBehind(batch, footPos, in hull, facing, velocity, animTime);
        }
        else if (wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, animTime, 1u);
        }
        else
        {
            ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footPos, col.Radius, hasRig ? rig!.WorldHeight : 35f, effectiveJumpHeight);
            ColorRgba footRing = restClip is not null
                ? ActorFeedbackRenderer.ResolveRestRingColor(restMode, animTime)
                : new ColorRgba(56, 189, 248, 150);
            batch.DrawCircle(footPos, col.Radius + 3.5f, footRing, 14, 1.3f);
        }

        float eval = downed
            ? 1f
            : action.IsActive
                ? action.Progress
                : (world.AttackSwingTimer > 0f ? 1f - Math.Clamp(world.AttackSwingTimer / 0.24f, 0f, 1f) : animTime);
        float flash = feel.ScaleFlash(world.LocalHitFlashTimer > 0f ? Math.Clamp(world.LocalHitFlashTimer / 0.16f, 0f, 0.8f) : 0f);

        // The body commits toward the target in every facing (docs/art/combat-animation.md §3.3).
        Vector2 lean = action.IsActive ? ActorClipResolver.AttackLean(in action) : Vector2.Zero;

        bool suppressArmJump = downed || action.IsActive || world.AttackSwingTimer > 0f || restClip is not null || clip == ActorClipResolver.EatClip;
        JumpVisualState jumpPose;
        if (isFlying)
        {
            _jumpMotion.ClearTrack(LocalActorTrackKey);
            jumpPose = default;
        }
        else
        {
            jumpPose = _jumpMotion.Sample(
                LocalActorTrackKey,
                jumpHeight,
                animTime,
                footPos,
                col.Radius,
                wade.IsWading,
                suppressArmJump,
                _jumpDust);
        }

        float runLean = 0f;
        if (hasRig && rig is not null && !isNorm && clip == WalkClip)
        {
            // Stride-synced: the walk advances with distance moved, so slows, wading and sprint change the cadence.
            LocomotionSample stride = _animStates.Locomote(LocalActorTrackKey, rig, velocity, animTime);
            (clip, eval, runLean) = (stride.Clip, stride.Time, stride.RunLean);
            if (isFlying && moving)
            {
                runLean = 0.09f;
            }
        }

        RigPoseLayers secondary = hasRig && rig is not null
            ? _animStates.StepSecondary(LocalActorTrackKey, rig, ForwardSpeed(velocity, facing), animTime)
            : default;

        if (art is not null && hasRig && rig is not null)
        {
            ItemSlot activeItem = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
                ? world.GetInventorySlot(world.SelectedHotbarSlot)
                : ItemSlot.Empty;
            uint shownId = restClip is not null || ((hull.IsAboard || riding) && !action.IsActive)
                ? 0U
                : (action.IsActive && action.EquippedItemId != 0U ? action.EquippedItemId : activeItem.ItemId);
            CompiledItemVectorArt? equipped = null;
            if (shownId != 0U)
            {
                _ = art.TryGetItem(shownId, out equipped);
            }

            ItemSlot headSlot = world.GetInventorySlot(PlayerInventoryLayout.HeadSlot);
            ItemSlot chestSlot = world.GetInventorySlot(PlayerInventoryLayout.ChestSlot);
            ItemSlot legsSlot = world.GetInventorySlot(PlayerInventoryLayout.LegsSlot);
            ItemSlot feetSlot = world.GetInventorySlot(PlayerInventoryLayout.FeetSlot);
            EnchantmentCatalog enchants = world.Items.Rules.Enchantments;
            ArmorVfx armorFx = new(
                ArmorLevel(in headSlot),
                ArmorGlow(enchants, in headSlot),
                ArmorLevel(in chestSlot),
                ArmorGlow(enchants, in chestSlot),
                ArmorLevel(in legsSlot),
                ArmorGlow(enchants, in legsSlot),
                ArmorLevel(in feetSlot),
                ArmorGlow(enchants, in feetSlot));
            VisualEquipmentLoadout loadout = new((ushort)headSlot.ItemId, (ushort)chestSlot.ItemId, (ushort)legsSlot.ItemId, (ushort)feetSlot.ItemId, (ushort)shownId, activeItem.UpgradeLevel, enchants.GetGlow(activeItem.Enchantments).Pack(), armorFx);

            DrawBehindFigure(batch, entityPos, world.CurrentAction);
            VectorRigRenderer.DrawEntityRig(
                batch,
                rig,
                footPos + jumpOffset + new Vector2(0f, riding ? -MountRenderer.SaddleLift : hull.IsAboard ? -BoatRenderer.DeckLift : suppressWade ? 0f : wade.Sink) + lean,
                dir8,
                clip,
                eval,
                isNorm,
                0f,
                flash,
                equipped,
                action,
                world.AttackSwingTimer,
                palette,
                loadout,
                art,
                overlays: (localVfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage | StillOverlay(feel) : RigOverlay.None,
                overlayTime: animTime,
                jumpPose: jumpPose,
                layers: _animStates.Update(LocalActorTrackKey, rig, clip, eval, isNorm, animTime) with
                {
                    RunLean = runLean,
                    HurtWeight = downed ? 0f : HurtLayerWeight(world.LocalHitFlashTimer, 1f),
                    HitRemaining = downed ? 0f : world.LocalHitFlashTimer,
                    CapeRadians = secondary.CapeRadians,
                    TailRadians = secondary.TailRadians,
                },
                reduceFlashes: feel.ReduceFlashes);
            if (!downed && (localVfx & (ActorVisualEffectMask.Stunned | ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned | ActorVisualEffectMask.Bleeding)) != 0)
            {
                DrawActorStatusParticles(batch, footPos + jumpOffset, col.Radius, rig.WorldHeight, localVfx, animTime, 1UL);
            }
            if (!downed && restClip is null)
            {
                WeaponTrailRenderer.Draw(batch, rig, equipped, footPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink), dir8, in action, loadout.WeaponUpgradeLevel);
            }
        }
        else
        {
            batch.FillCircle(entityPos + jumpOffset, col.Radius, new ColorRgba(56, 189, 248, 255));
        }

        if (restClip is not null)
        {
            ActorFeedbackRenderer.DrawRestFeedback(batch, footPos, restMode, animTime);
        }

        if (eating || consuming)
        {
            ActorFeedbackRenderer.DrawEatFeedback(batch, footPos + jumpOffset, dir8, world.LocalPlayerEatProgress, animTime);
        }

        if (!suppressWade)
        {
            WadingRenderer.DrawFront(batch, art, tileSize, footPos, in wade, velocity, animTime, 1u);
        }

        BoatRenderer.DrawFront(batch, footPos, in hull, facing, animTime);
        MountRenderer.DrawFront(batch, footPos + jumpOffset, mount, facing, gait);
    }

    /// <summary>Whether the own character lies down: on the death screen, or fallen in a rift, which shows none (ADR-106).</summary>
    internal static bool IsLocalFallen(IWorldReadModel world) => world.LocalDeath is not null || world.Rift.IsSelfDown;

    private static uint LocalHeldItemId(IWorldReadModel world) =>
        world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;

    private static ItemArchetype? HeldDefinition(IWorldReadModel world, uint itemId) =>
        itemId != 0U && world.Items.Rules.Items.TryGet(itemId, out ItemArchetype? def) ? def : null;

    public void DrawRemoteEntity(
        GeometryBatch batch,
        IWorldReadModel world,
        in RemoteEntityView remote,
        in SunShadow.State sun,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        List<PointLight> lights,
        float animTime,
        bool isNight = false)
    {
        if (remote.Kind == EntityKind.Projectile)
        {
            ProjectileRenderer.Draw(batch, in remote, lights, animTime);
            return;
        }

        if (remote.Kind == EntityKind.LootDrop)
        {
            LootDropRenderer.Draw(batch, art, in remote, animTime, feel.ReduceFlashes);
            return;
        }

        float r = remote.Radius > 0f ? remote.Radius : 7f;
        float jumpHeight = MathF.Max(0f, remote.JumpHeight);
        Vector2 footPos = new(remote.Position.X, remote.Position.Y + r);
        Vector2 jumpOffset = new(0f, -jumpHeight);
        Vector2 facing = remote.FacingDirection.LengthSquared() > 1e-4f
            ? remote.FacingDirection
            : (remote.Velocity.LengthSquared() > 4f ? Vector2.Normalize(remote.Velocity) : new Vector2(0f, 1f));
        facing = MonsterAttackAnimator.ResolveFacing(remote.Attack, facing);
        Direction8 dir8 = DirectionExtensions.FromVector(facing, Direction8.South);
        bool moving = remote.Velocity.LengthSquared() > 9f;
        bool attacking = remote.AttackAnimRemaining > 0f;
        float sessionFlash = remote.HitFlashRemaining > 0f ? Math.Clamp(remote.HitFlashRemaining / 0.16f, 0f, 0.8f) : 0f;
        float flash = feel.ScaleFlash(MathF.Max(sessionFlash, impact.FlashFor(remote.NetworkId) * 0.9f));

        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && remote.Kind switch
        {
            EntityKind.Player => CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out rig, out palette),
            EntityKind.Npc => art.TryGetNpc(remote.ArchetypeId, out rig),
            EntityKind.Monster or EntityKind.Pet => art.TryGetMonster(remote.ArchetypeId, out rig),
            EntityKind.Projectile or EntityKind.LootDrop or _ => false,
        };
        uint wadeSeed = (uint)remote.NetworkId;
        BoatRenderer.Hull hull = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f)
            ? BoatRenderer.Resolve(world.ChunkWorld, HeldDefinition(world, remote.EquippedWeaponId), remote.Position)
            : default;
        WadingRenderer.Wade wade = hull.IsAboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, remote.Position, hasRig ? rig!.WorldHeight : 35f, r);
        MountRenderer.Breed remoteMount = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f)
            ? MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, HeldDefinition(world, remote.EquippedWeaponId), remote.VisualEffects, remote.Position)
            : MountRenderer.Breed.None;
        bool remoteRiding = remoteMount != MountRenderer.Breed.None;
        bool suppressWade = jumpHeight > 2f;
        float remoteGait = remoteRiding ? _animStates.Gait(remote.NetworkId, remote.Velocity, animTime) : 0f;
        if (remoteRiding)
        {
            MountRenderer.DrawBehind(batch, footPos + jumpOffset, remoteMount, facing, remoteGait);
        }
        else if (hull.IsAboard)
        {
            BoatRenderer.DrawBehind(batch, footPos, in hull, facing, remote.Velocity, animTime);
        }
        else if (wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, animTime, wadeSeed);
        }
        else
        {
            ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footPos, r, hasRig ? rig!.WorldHeight : 35f, jumpHeight);
        }

        if (remote.Kind == EntityKind.Npc)
        {
            batch.DrawCircle(footPos, r + 2.5f, new ColorRgba(253, 224, 71, 110), 12, 1.1f);
        }
        else if (remote.Kind == EntityKind.Monster && remote.NetworkId == world.LockedTargetNetworkId)
        {
            float pulse = r + 5.5f + (MathF.Sin(animTime * 8f) * 1.4f);
            batch.DrawCircle(footPos, pulse, new ColorRgba(244, 63, 94, 225), 18, 1.8f);
            batch.DrawCircle(footPos, pulse + 3f, new ColorRgba(250, 204, 21, 160), 18, 1.1f);
        }

        ActorVisualEffectMask vfx = remote.VisualEffects;
        if ((vfx & ActorVisualEffectMask.RareSlimedTrait) != 0)
        {
            DrawRareSlimeAura(batch, footPos, r, animTime);
        }

        if ((vfx & ActorVisualEffectMask.WarHaste) != 0)
        {
            DrawWarHasteFeet(batch, footPos, r, animTime);
        }

        if ((vfx & ActorVisualEffectMask.Slimed) != 0)
        {
            DrawSlimedFeet(batch, footPos, r, animTime);
        }

        if ((vfx & ActorVisualEffectMask.Slowed) != 0 && (vfx & ActorVisualEffectMask.Slimed) == 0)
        {
            batch.DrawCircle(footPos + new Vector2(0f, 1f), r * 1.25f, new ColorRgba(96, 165, 250, 170), segments: 12, thickness: 1.3f);
        }

        if ((vfx & ActorVisualEffectMask.Frostbite) != 0)
        {
            batch.DrawCircle(footPos + new Vector2(0f, 1f), r * 1.32f, new ColorRgba(125, 211, 252, 185), segments: 12, thickness: 1.4f);
        }

        if ((vfx & ActorVisualEffectMask.IronAegis) != 0)
        {
            batch.DrawCircle(footPos + new Vector2(0f, 1f), r * 1.45f, new ColorRgba(250, 204, 21, 180), segments: 14, thickness: 1.4f);
        }

        if (art is not null && hasRig && rig is not null)
        {
            CompiledItemVectorArt? remoteWeapon = null;
            RigOverlay overlays = RigOverlay.None;
            VisualEquipmentLoadout remoteLoadout = default;
            string clip = moving && !hull.IsAboard && !remoteRiding ? WalkClip : "idle";
            ActionState remoteAction = default;
            bool norm = false;
            float eval = animTime + (remote.NetworkId % 7 * 0.13f);
            float trembleX = 0f;

            if (remote.Kind == EntityKind.Player)
            {
                remoteLoadout = new VisualEquipmentLoadout(
                    remote.EquippedHeadId,
                    remote.EquippedChestId,
                    remote.EquippedLegsId,
                    remote.EquippedFeetId,
                    hull.IsAboard || remoteRiding ? (ushort)0 : remote.EquippedWeaponId,
                    remote.WeaponUpgradeLevel,
                    remote.WeaponEnchantLines,
                    ArmorFxOf(in remote));
                if (remote.EquippedWeaponId != 0 && !hull.IsAboard && !remoteRiding)
                {
                    _ = art.TryGetItem(remote.EquippedWeaponId, out remoteWeapon);
                    if (PlayerLightResolver.TryGetItemLightSpec(world, remote.EquippedWeaponId, out float lightRadius, out ColorRgba lightColor, out float lightIntensity, out bool lightFlicker))
                    {
                        float flicker = lightFlicker
                            ? 0.94f + (0.06f * MathF.Sin((animTime * 11.5f) + (remote.NetworkId % 17))) + (0.03f * MathF.Cos((animTime * 17.3f) + (remote.NetworkId % 13)))
                            : 1f;
                        lights.Add(new PointLight(remote.Position + new Vector2(0f, -14f), lightRadius * flicker, lightColor, lightIntensity * flicker));
                    }
                }

                if (remote.MaxHealth > 0f && remote.CurrentHealth <= 0f)
                {
                    // A dead player lies where they fell until they respawn (ADR-031).
                    clip = DownedClip;
                    norm = true;
                    eval = 1f;
                }
                else if (attacking)
                {
                    remoteAction = new ActionState(
                        remote.ActiveActionKind,
                        MathF.Max(0.05f, remote.AttackAnimDuration),
                        remote.AttackAnimRemaining,
                        facing,
                        remote.EquippedWeaponId,
                        remote.ComboStep);
                    clip = ActorClipResolver.ResolveRemotePlayerAttackClip(rig, remote.ActiveActionKind, remote.ComboStep);
                    norm = true;
                    eval = remoteAction.Progress;
                }
                else if (ActorClipResolver.SwimClip(wade.State) is string swimClip)
                {
                    // The terrain is generated on the client, so a remote swimmer's depth needs no extra wire data.
                    clip = swimClip;
                }
                else if (jumpHeight > 1.5f)
                {
                    clip = "idle";
                }

                if ((vfx & ActorVisualEffectMask.WarHaste) != 0)
                {
                    overlays |= RigOverlay.Rage | StillOverlay(feel);
                }
            }
            else if (remote.Kind == EntityKind.Npc)
            {
                if (jumpHeight > 1.5f)
                {
                    clip = "idle";
                }
            }
            else if (remote.Kind is EntityKind.Monster or EntityKind.Pet)
            {
                if (remote.EquippedHeadId != 0 || remote.EquippedChestId != 0 || remote.EquippedLegsId != 0 || remote.EquippedFeetId != 0 || remote.EquippedWeaponId != 0)
                {
                    remoteLoadout = new VisualEquipmentLoadout(
                        remote.EquippedHeadId,
                        remote.EquippedChestId,
                        remote.EquippedLegsId,
                        remote.EquippedFeetId,
                        remote.EquippedWeaponId,
                        remote.WeaponUpgradeLevel,
                        remote.WeaponEnchantLines);
                    if (remote.EquippedWeaponId != 0)
                    {
                        _ = art.TryGetItem(remote.EquippedWeaponId, out remoteWeapon);
                    }
                }

                if (!remote.Attack.IsActive && !attacking && jumpHeight > 1.5f)
                {
                    clip = "idle";
                }

                // Night, rank, boss phase and rage are painted on the rig (eyes, outline, head mark, palette, flames), never as lights.
                overlays = (isNight && remote.Kind == EntityKind.Monster ? RigOverlay.NightGlow : RigOverlay.None) |
                           RigRankLook.Lasting(remote.Rank, rig.IsElite, remote.CurrentHealth, remote.MaxHealth, fallen: false) |
                           ((vfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage : RigOverlay.None) |
                           (remote.Kind == EntityKind.Monster ? RigOverlay.HostileEyes : RigOverlay.None) |
                           StillOverlay(feel);
                if (remote.Attack.IsActive)
                {
                    // Server-authoritative phase timeline (ADR-013): kind-specific clip, beats aligned to phase markers.
                    // ADR-036 D10: the telegraph takes the colour of the effect the monster can apply (green for poison).
                    AttackTelegraphRenderer.Draw(batch, footPos, remote.Attack, animTime, _monsterTints.Resolve(world, remote.ArchetypeId));
                    clip = MonsterAttackAnimator.ResolveClip(rig, remote.Attack.AttackKind);
                    AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? attackAnim)
                        ? attackAnim.PhaseMarks
                        : AttackPhaseMarks.Default;
                    eval = MonsterAttackAnimator.ToClipTime(remote.Attack.Phase, remote.Attack.PhaseProgress, in marks);
                    norm = true;
                    trembleX = MonsterAttackAnimator.WindupTrembleOffset(rig.WindupTremble, remote.Attack, animTime);
                }
                else if (attacking)
                {
                    clip = ActorClipResolver.ResolveMonsterFallbackClip(remote.ActiveActionKind);
                    norm = true;
                    eval = 1f - Math.Clamp(remote.AttackAnimRemaining / MathF.Max(0.05f, remote.AttackAnimDuration), 0f, 1f);
                }
            }

            if (!norm && remote.Kind is EntityKind.Monster or EntityKind.Npc)
            {
                eval = IdleTime(feel, clip, eval);
            }

            float remoteRunLean = 0f;
            if (rig is not null && !norm && clip == WalkClip)
            {
                LocomotionSample stride = _animStates.Locomote(remote.NetworkId, rig, remote.Velocity, animTime);
                (clip, eval, remoteRunLean) = (stride.Clip, stride.Time, stride.RunLean);
            }

            if (rig is not null)
            {
                bool remoteDead = remote.Kind == EntityKind.Player && remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
                bool suppressRemoteArms = remoteDead || remoteAction.IsActive || attacking || remote.Attack.IsActive;
                JumpVisualState jumpPose = remoteDead
                    ? default
                    : _jumpMotion.Sample(remote.NetworkId, jumpHeight, animTime, footPos, r, wade.IsWading, suppressRemoteArms, _jumpDust);

                // Live monsters fade and scale in over MonsterSpawnPose.DurationSeconds after they enter view.
                (float spawnOpacity, float spawnScale) = remote.Kind == EntityKind.Monster
                    ? MonsterSpawnPose.Sample(remote.SpawnAgeSeconds)
                    : (1f, 1f);

                // Monster hurt recoil: knocked back along -facing and squashed; bosses take 40% amplitude.
                Vector2 hurtOffset = Vector2.Zero;
                Vector2? hurtSquash = null;
                float hurtAmplitude = remote.Kind == EntityKind.Monster && remote.Rank == MonsterRank.Boss ? 0.4f : 1f;
                float hurtWeight = remoteDead ? 0f : HurtLayerWeight(remote.HitFlashRemaining, remote.Attack.IsActive ? hurtAmplitude * MonsterHurtPose.MidSwingAmplitude : hurtAmplitude);
                if (remote.Kind == EntityKind.Monster && !remote.Attack.IsActive && remote.HitFlashRemaining > 0f)
                {
                    // HitFlashRemaining counts down from the 0.16 s hit window set on the defender (MultiplayerSession.Packets.cs);
                    // the 0.16–0.18 s recoil tail is under 0.02 world units, so it is cut rather than tracked on a second timer.
                    float hitAge = MonsterHurtPose.HitWindowSeconds - remote.HitFlashRemaining;
                    (float hurtDistance, Vector2 hurtScale) = MonsterHurtPose.Sample(hitAge, hurtAmplitude);
                    Vector2 pushAxis = facing.LengthSquared() > 1e-4f ? -Vector2.Normalize(facing) : new Vector2(0f, -1f);
                    hurtOffset = pushAxis * hurtDistance;
                    hurtSquash = hurtScale;
                }

                float drawnHeight = ActorClipResolver.DrawnHeight(rig, in remote);
                RigPoseLayers remoteSecondary = _animStates.StepSecondary(remote.NetworkId, rig, remoteDead ? 0f : ForwardSpeed(remote.Velocity, facing), animTime);
                DrawBehindFigure(batch, remote.Position, in remoteAction);
                VectorRigRenderer.DrawEntityRig(
                    batch,
                    rig,
                    footPos + jumpOffset + hurtOffset + new Vector2(trembleX, remoteRiding ? -MountRenderer.SaddleLift : hull.IsAboard ? -BoatRenderer.DeckLift : suppressWade ? 0f : wade.Sink) + (remoteAction.IsActive ? ActorClipResolver.AttackLean(in remoteAction) : Vector2.Zero),
                    dir8,
                    clip,
                    eval,
                    norm,
                    drawnHeight * spawnScale,
                    flash,
                    equippedItem: remoteWeapon,
                    action: remoteAction,
                    swingTimer: remoteAction.IsActive ? 0f : remote.AttackAnimRemaining,
                    palette: palette,
                    equipment: remoteLoadout,
                    art: art,
                    overlays: overlays,
                    overlayTime: animTime + (remote.NetworkId % 11 * 0.37f),
                    jumpPose: jumpPose,
                    opacity: spawnOpacity,
                    extraStretch: hurtSquash,
                    layers: _animStates.Update(remote.NetworkId, rig, clip, eval, norm, animTime) with
                    {
                        RunLean = remoteRunLean,
                        HurtWeight = hurtWeight,
                        HitRemaining = remoteDead ? 0f : remote.HitFlashRemaining,
                        CapeRadians = remoteSecondary.CapeRadians,
                        TailRadians = remoteSecondary.TailRadians,
                    },
                    reduceFlashes: feel.ReduceFlashes);
                if (remoteAction.IsActive)
                {
                    WeaponTrailRenderer.Draw(batch, rig, remoteWeapon, footPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink), dir8, in remoteAction, remote.WeaponUpgradeLevel);
                }

                if (!suppressWade)
                {
                    WadingRenderer.DrawFront(batch, art, world.ChunkWorld.TileSize, footPos, in wade, remote.Velocity, animTime, wadeSeed);
                }

                BoatRenderer.DrawFront(batch, footPos, in hull, facing, animTime);
                MountRenderer.DrawFront(batch, footPos + jumpOffset, remoteMount, facing, remoteGait);

                if (!remoteDead && (vfx & (ActorVisualEffectMask.Stunned | ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned | ActorVisualEffectMask.Bleeding)) != 0)
                {
                    DrawActorStatusParticles(batch, footPos + jumpOffset, r, drawnHeight * spawnScale, vfx, animTime, remote.NetworkId);
                }

                return;
            }
        }

        batch.FillCircle(remote.Position + jumpOffset, r, new ColorRgba(250, 204, 21, 255));
        if ((vfx & (ActorVisualEffectMask.Stunned | ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned | ActorVisualEffectMask.Bleeding)) != 0)
        {
            DrawActorStatusParticles(batch, footPos + jumpOffset, r, r * 2f, vfx, animTime, remote.NetworkId);
        }
    }

    internal static RigOverlay StillOverlay(ImpactFeelOptions feel) =>
        feel.ReduceFlashes || feel.ReduceMotion ? RigOverlay.Still : RigOverlay.None;

    /// <summary>Gets the time an idle clip is sampled at: held on its first pose with reduced motion.</summary>
    internal static float IdleTime(ImpactFeelOptions feel, string clip, float time) =>
        feel.ReduceMotion && clip == "idle" ? 0f : time;

    // Speed along the screen-horizontal facing: the rigs draw side views mirrored, so the spring lag follows the facing
    // side, and backing off (kiting) swings the cape the other way.
    private static float ForwardSpeed(Vector2 velocity, Vector2 facing) => facing.X < 0f ? -velocity.X : velocity.X;

    // Additive hurt layer weight from a hit flash timer that counts down from MonsterHurtPose.HitWindowSeconds.
    private static float HurtLayerWeight(float hitFlashRemaining, float amplitude) =>
        hitFlashRemaining > 0f ? MonsterHurtPose.Weight(MonsterHurtPose.HitWindowSeconds - hitFlashRemaining) * amplitude : 0f;

    // The far half of an effect that surrounds its caster; DrawActionTrails paints the rest over the figures.
    private static void DrawBehindFigure(GeometryBatch batch, Vector2 position, in ActionState action)
    {
        if (action.IsActive && ActorClipResolver.ReleaseVfxProgress(action.Kind, action.ComboStep, action.Progress) is float progress)
        {
            ActionVfxRenderer.DrawBehind(batch, position, action.Kind, progress);
        }
    }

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

    private static void DrawRareSlimeAura(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.92f + (0.08f * MathF.Sin(animTime * 4.5f));
        ColorRgba ring = new(74, 222, 128, 175);
        ColorRgba droplet = new(163, 230, 53, 215);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.28f * pulse, ring, segments: 12, thickness: 1.4f);
        for (int i = 0; i < 3; i++)
        {
            float angle = (animTime * 2.1f) + (i * (MathF.Tau / 3f));
            Vector2 p = footPos + new Vector2(MathF.Cos(angle) * radius * 1.15f, -3f + (MathF.Sin(angle) * radius * 0.45f));
            batch.FillCircle(p, 1.8f, droplet, segments: 6);
        }
    }

    private static void DrawWarHasteFeet(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.9f + (0.14f * MathF.Sin(animTime * 11f));
        ColorRgba outer = new(239, 68, 68, 210);
        ColorRgba inner = new(249, 115, 22, 150);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.42f * pulse, outer, segments: 14, thickness: 1.8f);
        batch.FillCircle(footPos + new Vector2(0f, 1f), radius * 1.1f * pulse, inner, segments: 12);
    }

    private static void DrawSlimedFeet(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.88f + (0.12f * MathF.Sin(animTime * 6f));
        ColorRgba darkSlime = new(46, 125, 50, 175);
        ColorRgba brightSlime = new(134, 239, 108, 220);
        batch.FillCircle(footPos + new Vector2(0f, 1f), radius * 1.35f * pulse, darkSlime, segments: 12);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.4f * pulse, brightSlime, segments: 12, thickness: 1.5f);
    }

    private static void DrawActorStatusParticles(
        GeometryBatch batch,
        Vector2 footPos,
        float radius,
        float actorHeight,
        ActorVisualEffectMask vfx,
        float animTime,
        ulong seed)
    {
        float phaseSeed = seed % 17 * 0.37f;
        if ((vfx & ActorVisualEffectMask.Stunned) != 0)
        {
            Vector2 headCenter = footPos + new Vector2(0f, -(actorHeight + 4f));
            for (int i = 0; i < 3; i++)
            {
                float a = (animTime * 5.5f) + phaseSeed + (i * (MathF.Tau / 3f));
                Vector2 p = headCenter + new Vector2(MathF.Cos(a) * MathF.Max(6f, radius * 0.85f), MathF.Sin(a) * 2.5f);
                batch.FillCircle(p, 2.0f, StatusEffectTints.Stun, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Burning) != 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float cycle = ((animTime * 1.8f) + phaseSeed + (i * 0.33f)) % 1f;
                float xOff = (i - 1) * (radius * 0.55f);
                Vector2 p = footPos + new Vector2(xOff, -4f - (cycle * actorHeight * 0.9f));
                batch.FillCircle(p, 2.2f * (1f - (cycle * 0.5f)), StatusEffectTints.Burn, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Poisoned) != 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float cycle = ((animTime * 1.4f) + phaseSeed + 0.2f + (i * 0.33f)) % 1f;
                float xOff = ((i % 2 == 0 ? 1f : -1f) * radius * 0.5f) + (MathF.Sin((animTime * 4f) + i) * 2f);
                Vector2 p = footPos + new Vector2(xOff, -3f - (cycle * actorHeight * 0.8f));
                batch.FillCircle(p, 1.9f, StatusEffectTints.Poison, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Bleeding) != 0)
        {
            for (int i = 0; i < 2; i++)
            {
                float cycle = ((animTime * 1.6f) + phaseSeed + 0.5f + (i * 0.5f)) % 1f;
                float xOff = (i == 0 ? -0.45f : 0.45f) * radius;
                Vector2 p = footPos + new Vector2(xOff, -(actorHeight * 0.55f) + (cycle * actorHeight * 0.5f));
                batch.FillCircle(p, 1.8f, StatusEffectTints.Bleed, segments: 6);
            }
        }
    }

    /// <summary>Gets a remote player's replicated armour forge levels and glows (ADR-055).</summary>
    internal static ArmorVfx ArmorFxOf(in RemoteEntityView remote) => remote.ArmorFx;

    // Prompt #19: the local player's worn armour shows its forge sheen and enchant aura on the rig.
    private static byte ArmorLevel(in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : slot.UpgradeLevel;

    private static byte ArmorGlow(EnchantmentCatalog enchants, in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : enchants.GetGlow(slot.Enchantments).Pack();

    internal static byte ArmorLevel(ReadOnlySpan<ItemSlot> slots, int index) =>
        index < slots.Length ? slots[index].UpgradeLevel : (byte)0;

    internal static byte ArmorGlow(EnchantmentCatalog enchants, ReadOnlySpan<ItemSlot> slots, int index) =>
        index < slots.Length ? enchants.GetGlow(slots[index].Enchantments).Pack() : (byte)0;
}
