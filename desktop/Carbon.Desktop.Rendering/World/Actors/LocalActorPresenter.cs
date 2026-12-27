// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Actors.Motion;
using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the local player: the figure, what it rides or wades in, and what surrounds it (SRP).</summary>
internal sealed class LocalActorPresenter(IVectorArtLibrary? art, FigureAnimator motion, JumpMotionTracker jumpMotion, JumpDustVfx jumpDust, MountChoreography mounts, BoatChoreography boats, ActContactEffects acts)
{
    private const string DownedClip = "downed";
    private const string WalkClip = "walk";
    internal const ulong LocalActorTrackKey = ulong.MaxValue;

    private readonly CastDirector _fishing = new();
    private readonly HeldTip _rodTip = new();

    /// <summary>Gets the plate of the catch the hero holds up, as last drawn, or <see langword="null"/>.</summary>
    public CatchCard? Catch { get; private set; }

    /// <summary>Forgets the plate of the last frame, for a frame that may not draw the hero.</summary>
    public void ForgetCatch() => this.Catch = null;

    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        Entity entity,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        bool previewDowned,
        bool plain,
        float animTime,
        BodySigns signs)
    {
        if (!ActorFooting.TryLocal(world, entity, art, previewDowned, animTime, out ActorFooting footing))
        {
            return;
        }

        WorldSimulation sim = world.Simulation;
        Vector2 entityPos = world.LocalPlayerInterpolatedPosition;
        bool isFlying = world.IsLocalPlayerCreativeFlying;
        float jumpHeight = MathF.Max(0f, world.LocalPlayerJumpHeight);
        float effectiveJumpHeight = footing.Jump;
        ref readonly Collider2D col = ref sim.Entities.GetCollider(entity);
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float tileSize = world.ChunkWorld.TileSize;
        Vector2 footPos = footing.Foot;
        Vector2 jumpOffset = new(0f, -effectiveJumpHeight);
        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out rig, out palette);
        bool fallen = WorldActorRenderer.IsLocalFallen(world);
        WadingRenderer.Wade wade = footing.Wade;
        ActorVisualEffectMask localVfx = WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects;
        bool riding = footing.IsRiding;
        ActionState action = ActorClipResolver.ShownAction(world.Pose.Action, impact);
        Vector2 facing = action.IsActive
            ? action.AimDirection
            : (world.Pose.Facing.LengthSquared() > 1e-4f ? world.Pose.Facing : world.Pose.AimDirection);
        // ADR-187 D5: a traveller preparing a journey turns to the viewer.
        bool atOnce = action.IsActive || world.Pose.SwingTimer > 0f || world.Pose.HitFlashTimer > 0f;
        Direction8 dir8 = world.Travel.Journey.Preparing
            ? Direction8.South
            : motion.Face(LocalActorTrackKey, facing, atOnce, feel.ReduceMotion, animTime);
        bool downed = previewDowned || fallen;
        bool moving = ActorGait.IsDrawnWalking(velocity);
        bool carried = riding || footing.Aboard || wade.State != SwimState.Walking;
        if (!ActPicture.IsShown(action.Kind, moving, carried))
        {
            action = default;
        }

        bool acting = !downed && action.IsActive && ActPicture.IsAct(action.Kind);
        bool eating = !downed && world.Needs.EatProgress >= 0f;
        bool consuming = !downed && action.IsActive && action.Kind is ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink;
        string clip = downed ? DownedClip : ActorClipResolver.ResolveCharacterClip(rig, action, world.Pose.SwingTimer, moving);
        ItemSlot activeItem = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? world.GetInventorySlot(world.SelectedHotbarSlot)
            : ItemSlot.Empty;
        bool hasRod = CastDirector.HoldsRod(ActorMotion.HeldDefinition(world, activeItem.ItemId), downed, riding, footing.Aboard);
        FishingView line = world.Fishing.View;
        CastScene fishing = _fishing.Prepare(in line, entityPos, tileSize, hasRod, feel, animTime);
        CastBody body = CastBody.Of(in fishing, entityPos, moving);
        dir8 = body.Facing(dir8);
        float swingTimer = world.Pose.SwingTimer;
        if (body.Posed)
        {
            // The cast's own action is not a swing.
            action = default;
            swingTimer = 0f;
        }

        bool isNorm = downed || action.IsActive || swingTimer > 0f;
        RestMode restMode = body.Posed ? RestMode.None : footing.Rest; // nobody rests with a line out
        string? restClip = ActorClipResolver.RestClip(restMode);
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

        WaterFeel water = new(feel.ReduceMotion, feel.ReduceFlashes, plain);
        BoatSailor sailor = new(LocalActorTrackKey, footing.Boat, footPos, dir8, velocity);
        BoatScene boat = boats.Prepare(in sailor, feel, batch.MinLineThickness > 0f, animTime);
        if (footing.Aboard && !isNorm && restClip is null && clip != ActorClipResolver.EatClip)
        {
            clip = "idle"; // a sailor stands; the boat does the moving
        }

        // At the oars the clip runs with the stroke, at the tiller with the clock.
        bool rowing = false;
        if (!isNorm && restClip is null && clip != ActorClipResolver.EatClip && boat.SailorClip is { } sailorClip)
        {
            clip = sailorClip;
            rowing = boat.SailorFollowsStroke;
        }

        if (acting)
        {
            clip = ActClips.Of(action.Kind, dir8, ActSpot.IsChest(world.ChunkWorld, entityPos, action.AimDirection), action.Mends) ?? clip;
        }

        ActionState worked = acting ? action : default;
        acts.Observe(LocalActorTrackKey, in worked, world, footPos, action.AimDirection, !plain && !feel.ReduceMotion);

        Vector2 stand = boat.Boat is not null ? boat.SailorFoot : footPos;
        bool suppressWade = isFlying || footing.ClearOfWater;
        RiderMoment rider = new(LocalActorTrackKey, footing.Mount, footPos + jumpOffset, dir8, velocity, action.IsActive || swingTimer > 0f, localVfx, !downed && !isFlying && footing.CanGetOnOrOff);
        MountScene mounted = mounts.Prepare(in rider, feel, batch.MinLineThickness > 0f, animTime);
        if (!isNorm && mounted.RiderClip is { } riderClip)
        {
            clip = riderClip; // a rider sits; the mount does the walking
        }

        if (mounted.Mount is not null)
        {
            MountPresenter.DrawBehind(batch, in mounted);
        }
        else if (boat.Boat is not null)
        {
            BoatPresenter.DrawBehind(batch, in boat, world.ChunkWorld);
        }

        if (mounted.Mount is null && !boat.ShowsHull && wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, velocity, animTime, 1u, water);
        }

        float eval = downed
            ? 1f
            : action.IsActive
                ? action.Progress
                : (swingTimer > 0f ? 1f - Math.Clamp(swingTimer / 0.24f, 0f, 1f) : Waiting.Breath(LocalActorTrackKey, animTime));
        float flash = feel.ScaleFlash(world.Pose.HitFlashTimer > 0f ? Math.Clamp(world.Pose.HitFlashTimer / HurtWindow.Seconds, 0f, 0.8f) : 0f);

        // The body commits toward the target in every facing (docs/art/combat-animation.md §3.3).
        Vector2 lean = action.IsActive ? ActorClipResolver.AttackLean(in action) : Vector2.Zero;

        bool suppressArmJump = downed || action.IsActive || swingTimer > 0f || restClip is not null || clip == ActorClipResolver.EatClip;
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
            if (riding)
            {
                jumpPose = default; // the saddle holds a rider still
            }
        }

        float runLean = 0f;
        float legSwing = 1f;
        if (hasRig && rig is not null && !isNorm && clip == WalkClip)
        {
            // Stride-synced: the walk advances with distance moved, so slows, wading and sprint change the cadence.
            LocomotionSample stride = motion.Walk(LocalActorTrackKey, rig, velocity, animTime);
            (clip, eval, runLean, legSwing) = (stride.Clip, stride.Time, stride.RunLean, stride.LegSwing);
            if (isFlying && moving)
            {
                (runLean, legSwing) = (0.09f, 1f);
            }
        }

        // ADR-187 D5: a traveller stands still with their arms raised while the journey is prepared.
        if (world.Travel.Journey.Preparing && !isNorm && !riding && !footing.Aboard && JourneyPose.Fits(rig))
        {
            (clip, eval, runLean, legSwing) = (JourneyPose.Clip, JourneyPose.At(animTime, feel.ReduceMotion), 0f, 1f);
            isNorm = true;
        }

        RigPoseLayers secondary = hasRig && rig is not null
            ? motion.Swing(
                LocalActorTrackKey, rig, ActorMotion.ForwardSpeed(velocity, facing), animTime,
                CapeBlow.Radians(world.ChunkWorld, footPos, motion.Wind, wade.IsWading), VectorRigRenderer.IsMirrored(dir8))
            : default;

        if (body.Pose.Clip is { } holding)
        {
            clip = holding;
        }

        bool onFoot = !downed && !carried && !isFlying && jumpHeight <= 1.5f && restClip is null && !body.Posed;
        RigPoseLayers bearing = hasRig && rig is not null
            ? motion.Bear(new Stance(LocalActorTrackKey, rig, velocity, animTime)
            {
                OnFoot = onFoot,
                Idle = onFoot && !moving && !isNorm && clip == ActorClipResolver.IdleClip && world.Pose.HitFlashTimer <= 0f,
                Hero = true,
                ReduceMotion = feel.ReduceMotion,
                Low = plain,
            })
            : default;

        CompiledVectorAnimation? legs = null;
        float legsTime = 0f;
        if (acting && hasRig && rig is not null)
        {
            (legs, legsTime) = ActLegs.Of(
                rig, motion, LocalActorTrackKey, action.Kind, ActLegs.Seat(mounted.RiderClip, footing.Aboard, boat.SailorClip),
                moving && !carried, velocity, animTime);
        }

        Vector2 rodTip = entityPos + new Vector2(0f, -20f);
        if (art is not null && hasRig && rig is not null)
        {
            uint shownId = restClip is not null || !body.Pose.ShowsRod || ((footing.Aboard || riding) && !action.IsActive)
                ? 0U
                : (action.IsActive && action.EquippedItemId != 0U ? action.EquippedItemId : activeItem.ItemId);
            CompiledItemVectorArt? equipped = null;
            if (shownId != 0U)
            {
                _ = art.TryGetItem(shownId, out equipped);
            }

            if (acting)
            {
                (equipped, shownId) = ActTool.Of(art, world.Items.Rules, action.Kind, shownId, ActorMotion.BagBuildTool(world), VectorRigRenderer.IsMirrored(dir8));
            }

            VisualEquipmentLoadout loadout = WornLoadout.Of(world, (ushort)shownId, activeItem.UpgradeLevel, world.Items.Rules.Enchantments.GetGlow(activeItem.Enchantments).Pack());
            if (acting)
            {
                loadout = ActTool.Holding(loadout, shownId);
            }

            ActorMotion.DrawBehindFigure(batch, entityPos, world.Pose.Action);
            float glyphTime = feel.ReduceMotion || plain ? 0f : animTime;
            SignLevels levels = signs.Of(LocalActorTrackKey, localVfx);
            if (!downed)
            {
                ActorStatusPainter.DrawBehind(batch, stand + jumpOffset, col.Radius, rig.WorldHeight, in levels, glyphTime, 1UL);
            }

            bool tinted = wade.IsWading && !suppressWade && !boat.ShowsHull;
            int bodyMark = WadingRenderer.BeginBody(batch, tinted);
            VectorRigRenderer.DrawEntityRig(
                batch,
                rig,
                mounted.Mount is not null
                    ? mounted.RiderFoot + lean
                    : stand + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink) + lean,
                dir8,
                clip,
                rowing ? boat.Stroke : eval,
                isNorm || rowing,
                0f,
                flash,
                equipped,
                action,
                swingTimer,
                palette,
                loadout,
                art,
                overlays: (localVfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage | WorldActorRenderer.StillOverlay(feel) : RigOverlay.None,
                overlayTime: animTime,
                jumpPose: jumpPose,
                tilt: mounted.RiderTilt,
                layers: ActorMotion.WithHit(motion.Show(LocalActorTrackKey, rig, clip, rowing ? boat.Stroke : eval, isNorm || rowing, animTime) with
                {
                    RunLean = runLean,
                    LegSwing = legSwing,
                    SinkPixels = bearing.SinkPixels,
                    LeanRadians = bearing.LeanRadians,
                    Gesture = bearing.Gesture,
                    GestureTime = bearing.GestureTime,
                    GestureWeight = bearing.GestureWeight,
                    HurtWeight = downed ? 0f : ActorMotion.HurtLayerWeight(world.Pose.HitFlashTimer, 1f),
                    CapeRadians = secondary.CapeRadians,
                    TailRadians = secondary.TailRadians,
                    LegsClip = legs,
                    LegsTime = legsTime,
                    Upright = acting && feel.ReduceMotion,
                }, world.Pose.HitFlashTimer, downed),
                reduceFlashes: feel.ReduceFlashes,
                heldTipAngle: body.TipAngle,
                heldTip: _rodTip,
                heldBend: body.Pose.Bend);
            if (tinted)
            {
                WadingRenderer.DrawFront(batch, bodyMark, art, tileSize, footPos, in wade, velocity, dir8, animTime, 1u, water);
            }

            rodTip = _rodTip.Position ?? rodTip;
            if (!downed)
            {
                ActorStatusPainter.Draw(batch, stand + jumpOffset, col.Radius, rig.WorldHeight, in levels, glyphTime, 1UL);
            }

            if (!downed && restClip is null && !body.Posed)
            {
                WeaponTrailRenderer.Draw(batch, rig, equipped, stand + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink), dir8, in action, loadout.WeaponUpgradeLevel);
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
            ActorFeedbackRenderer.DrawEatFeedback(batch, stand + jumpOffset, dir8, world.Needs.EatProgress, animTime);
        }

        BoatPresenter.DrawFront(batch, in boat, world.ChunkWorld);
        MountPresenter.DrawFront(batch, in mounted);
        // What is held up sinks with a wader and rises with a jump.
        Vector2 standing = entityPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink);
        FishingPresenter.Draw(batch, art, in fishing, rodTip, standing, ItemRarities.Of(world.Items.Rules, fishing.ItemId));
        FishingPresenter.DrawBiteMark(batch, in fishing, standing);
        this.Catch = CatchCard.Of(in fishing, standing);
    }
}
