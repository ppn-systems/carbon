// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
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
using Carbon.Items.Enchanting;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Terrain;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the local player: the figure, what it rides or wades in, and what surrounds it (SRP).</summary>
internal sealed class LocalActorPresenter(IVectorArtLibrary? art, ActorAnimationTracker animStates, JumpMotionTracker jumpMotion, JumpDustVfx jumpDust)
{
    private const string DownedClip = "downed";
    private const string WalkClip = "walk";
    private const ulong LocalActorTrackKey = ulong.MaxValue;

    private readonly SlowEffectTrail _slowTrail = new();
    private float _slowTrailTime;

    public void Draw(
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
        bool fallen = WorldActorRenderer.IsLocalFallen(world);
        BoatRenderer.Hull hull = isFlying || fallen
            ? default
            : BoatRenderer.Resolve(world.ChunkWorld, ActorMotion.HeldDefinition(world, LocalHeldItemId(world)), entityPos);
        WadingRenderer.Wade wade = isFlying || hull.IsAboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, entityPos, hasRig ? rig!.WorldHeight : 35f, col.Radius);
        (bool isSlowed, ActorVisualEffectMask localVfx) = WorldActorRenderer.ResolveLocalStatusVisuals(world);
        _slowTrail.Update(footPos, animTime - _slowTrailTime, isSlowed);
        _slowTrailTime = animTime;
        _slowTrail.Draw(batch, col.Radius * 1.1f);
        if ((localVfx & ActorVisualEffectMask.WarHaste) != 0)
        {
            GroundMarkerRenderer.DrawWarHasteFeet(batch, footPos, col.Radius, animTime);
        }

        if ((localVfx & ActorVisualEffectMask.Slimed) != 0)
        {
            GroundMarkerRenderer.DrawSlimedFeet(batch, footPos, col.Radius, animTime);
        }

        MountRenderer.Breed mount = isFlying || fallen
            ? MountRenderer.Breed.None
            : MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, ActorMotion.HeldDefinition(world, LocalHeldItemId(world)), localVfx, entityPos);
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
        float gait = riding ? animStates.Gait(LocalActorTrackKey, velocity, animTime) : 0f;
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
            jumpMotion.ClearTrack(LocalActorTrackKey);
            jumpPose = default;
        }
        else
        {
            jumpPose = jumpMotion.Sample(
                LocalActorTrackKey,
                jumpHeight,
                animTime,
                footPos,
                col.Radius,
                wade.IsWading,
                suppressArmJump,
                jumpDust);
        }

        float runLean = 0f;
        if (hasRig && rig is not null && !isNorm && clip == WalkClip)
        {
            // Stride-synced: the walk advances with distance moved, so slows, wading and sprint change the cadence.
            LocomotionSample stride = animStates.Locomote(LocalActorTrackKey, rig, velocity, animTime);
            (clip, eval, runLean) = (stride.Clip, stride.Time, stride.RunLean);
            if (isFlying && moving)
            {
                runLean = 0.09f;
            }
        }

        RigPoseLayers secondary = hasRig && rig is not null
            ? animStates.StepSecondary(LocalActorTrackKey, rig, ActorMotion.ForwardSpeed(velocity, facing), animTime)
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

            ActorMotion.DrawBehindFigure(batch, entityPos, world.CurrentAction);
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
                overlays: (localVfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.EnrageAura : RigOverlay.None,
                overlayTime: animTime,
                jumpPose: jumpPose,
                layers: animStates.Update(LocalActorTrackKey, rig, clip, eval, isNorm, animTime) with
                {
                    RunLean = runLean,
                    HurtWeight = downed ? 0f : ActorMotion.HurtLayerWeight(world.LocalHitFlashTimer, 1f),
                    CapeRadians = secondary.CapeRadians,
                    TailRadians = secondary.TailRadians,
                },
                reduceFlashes: feel.ReduceFlashes);
            if (!downed && (localVfx & (ActorVisualEffectMask.Stunned | ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned | ActorVisualEffectMask.Bleeding)) != 0)
            {
                ActorStatusPainter.Draw(batch, footPos + jumpOffset, col.Radius, rig.WorldHeight, localVfx, animTime, 1UL);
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

    private static uint LocalHeldItemId(IWorldReadModel world) =>
        world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;

    // Prompt #19: the local player's worn armour shows its forge sheen and enchant aura on the rig.
    private static byte ArmorLevel(in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : slot.UpgradeLevel;

    private static byte ArmorGlow(EnchantmentCatalog enchants, in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : enchants.GetGlow(slot.Enchantments).Pack();
}
