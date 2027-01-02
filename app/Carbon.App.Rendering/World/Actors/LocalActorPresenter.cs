// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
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
using Carbon.App.Rendering.World.Fishing;
using Carbon.App.Rendering.World.Fishing.Painters;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.App.VectorArt.Rendering.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>Draws the local player: the figure, what it rides or wades in, and what surrounds it (SRP).</summary>
internal sealed class LocalActorPresenter(IVectorArtLibrary? art, FigureAnimator motion, AirTrack air, MountChoreography mounts, BoatChoreography boats, ActContactEffects acts, BodySigns signs)
{
    private const string DownedClip = "downed";
    internal const ulong LocalActorTrackKey = ulong.MaxValue;

    private readonly CastDirector _fishing = new();
    private readonly HeldTip _rodTip = new();

    /// <summary>Gets the plate of the catch the hero holds up, as last drawn, or <see langword="null"/>.</summary>
    public CatchCard? Catch { get; private set; }

    /// <summary>Forgets the plate of the last frame, for a frame that may not draw the hero.</summary>
    public void ForgetCatch() => this.Catch = null;

    public void Draw(
        GeometryBatch batch,
        in FigureViews views,
        in HeroViews own,
        ITravelSession travel,
        Entity entity,
        ImpactPresenter impact,
        in DrawMoment moment)
    {
        (ImpactFeelOptions feel, float animTime, bool plain, bool previewDowned) = (moment.Feel, moment.Time, moment.Plain, moment.Downed);
        // ADR-202 D11: who looks on has no body to show.
        if (own.Combat.Death.IsLookingOn)
        {
            air.Riders.Forget(LocalActorTrackKey);
            SpectatorWisp.Draw(batch, views.Terrain.LocalPlayerInterpolatedPosition, animTime, feel.ReduceMotion);
            return;
        }

        if (!ActorFooting.TryLocal(views, own, entity, art, previewDowned, animTime, out ActorFooting footing))
        {
            return;
        }

        WorldSimulation sim = views.Terrain.Simulation;
        Vector2 entityPos = views.Terrain.LocalPlayerInterpolatedPosition;
        bool isFlying = own.Combat.IsLocalPlayerFlying && !previewDowned && !WorldActorRenderer.IsLocalFallen(own);
        if (isFlying)
        {
            footing = FlightClouds.Aloft(in footing);
        }

        float jumpHeight = MathF.Max(0f, views.Terrain.LocalPlayerJumpHeight);
        // With motion reduced a flyer hangs still; its footing bobs all the same, for the shadow.
        float effectiveJumpHeight = isFlying && feel.ReduceMotion ? jumpHeight : footing.Jump;
        ref readonly Collider2D col = ref sim.Entities.GetCollider(entity);
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float tileSize = views.Terrain.ChunkWorld.TileSize;
        Vector2 footPos = footing.Foot;
        Vector2 jumpOffset = new(0f, -effectiveJumpHeight);
        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && CharacterLookResolver.TryResolve(art, views.Profile.Races.Current, views.Profile.LocalPlayerLook, out rig, out palette);
        bool fallen = WorldActorRenderer.IsLocalFallen(own);
        // ADR-206 D2: in a bed the figure is all there is to draw.
        if (footing.InBed && art is not null && hasRig && rig is not null)
        {
            air.Riders.Forget(LocalActorTrackKey);
            RestPicture rest = own.Combat.Needs.RestPicture;
            SleeperPainter.Draw(batch, art, rig, palette, in rest, rest.Body + new Vector2(0f, col.Radius), tileSize, feel.ReduceMotion ? 0f : animTime);
            SleeperPainter.DrawSigns(batch, in rest, tileSize, animTime);
            this.Catch = null;
            return;
        }

        WadingRenderer.Wade wade = footing.Wade;
        ActorVisualEffectMask localVfx = WorldActorRenderer.ResolveLocalStatusVisuals(own.Combat).VisualEffects;
        bool riding = footing.IsRiding;
        ActionState action = ActorClipResolver.ShownAction(own.Combat.Pose.Action, impact);
        Vector2 facing = action.IsActive
            ? action.AimDirection
            : (own.Combat.Pose.Facing.LengthSquared() > 1e-4f ? own.Combat.Pose.Facing : own.Combat.Pose.AimDirection);
        // ADR-187 D5: a traveller preparing a journey turns to the viewer.
        bool atOnce = action.IsActive || own.Combat.Pose.SwingTimer > 0f || own.Combat.Pose.HitFlashTimer > 0f;
        Direction8 dir8 = travel.Journey.Preparing ? Direction8.South : motion.Face(LocalActorTrackKey, facing, atOnce, feel.ReduceMotion, animTime);
        bool downed = previewDowned || fallen;
        bool moving = !isFlying && ActorGait.IsDrawnWalking(velocity); // a flyer stands on the cloud
        bool carried = riding || footing.Aboard || wade.State != SwimState.Walking;
        if (!ActPicture.IsShown(action.Kind, moving, carried))
        {
            action = default;
        }

        bool acting = !downed && action.IsActive && ActPicture.IsAct(action.Kind);
        bool eating = !downed && own.Combat.Needs.EatProgress >= 0f;
        bool consuming = !downed && action.IsActive && action.Kind is ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink;
        string clip = downed ? DownedClip : ActorClipResolver.ResolveCharacterClip(rig, action, own.Combat.Pose.SwingTimer, moving);
        ItemSlot activeItem = views.Inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? views.Inventory.GetInventorySlot(views.Inventory.SelectedHotbarSlot)
            : ItemSlot.Empty;
        bool hasRod = CastDirector.HoldsRod(ActorMotion.HeldDefinition(views.Inventory, activeItem.ItemId), downed, riding, footing.Aboard);
        FishingView line = views.Terrain.Fishing.View;
        bool slipping = views.Terrain.Fishing.Fight is { IsRunning: true, IsCovering: false };
        CastScene fishing = _fishing.Prepare(in line, entityPos, tileSize, hasRod, feel, animTime, slipping);
        CastBody body = CastBody.Of(in fishing, entityPos, moving);
        dir8 = body.Facing(dir8);
        float swingTimer = own.Combat.Pose.SwingTimer;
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
            clip = ActClips.Of(action.Kind, dir8, ActSpot.IsChest(views.Terrain.ChunkWorld, entityPos, action.AimDirection), action.Mends) ?? clip;
        }

        ActionState worked = acting ? action : default;
        acts.Observe(LocalActorTrackKey, in worked, views.Terrain, footPos, action.AimDirection, !plain && !feel.ReduceMotion);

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
            BoatPresenter.DrawBehind(batch, in boat, views.Terrain.ChunkWorld);
        }

        if (mounted.Mount is null && !boat.ShowsHull && wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, velocity, animTime, 1u, water);
        }

        float eval = downed
            ? 1f
            : action.IsActive
                ? action.Progress
                : (swingTimer > 0f ? 1f - Math.Clamp(swingTimer / 0.24f, 0f, 1f) : animTime);
        float flash = feel.ScaleFlash(own.Combat.Pose.HitFlashTimer > 0f ? Math.Clamp(own.Combat.Pose.HitFlashTimer / HurtWindow.Seconds, 0f, 0.8f) : 0f);

        // The body commits toward the target in every facing (docs/art/combat-animation.md §3.3).
        Vector2 lean = action.IsActive ? ActorClipResolver.AttackLean(in action) : Vector2.Zero;

        bool suppressArmJump = downed || action.IsActive || swingTimer > 0f || restClip is not null || clip == ActorClipResolver.EatClip;
        JumpVisualState jumpPose;
        if (isFlying)
        {
            air.Motion.ClearTrack(LocalActorTrackKey);
            jumpPose = default;
        }
        else
        {
            jumpPose = air.Motion.Sample(
                LocalActorTrackKey,
                jumpHeight,
                animTime,
                footPos,
                col.Radius,
                wade.IsWading,
                suppressArmJump,
                air.Dust);
            if (riding)
            {
                jumpPose = default; // the saddle holds a rider still
            }
        }

        // ADR-187 D5: a traveller stands still with their arms raised while the journey is prepared.
        if (travel.Journey.Preparing && !isNorm && !riding && !footing.Aboard && JourneyPose.Fits(rig))
        {
            (clip, eval) = (JourneyPose.Clip, JourneyPose.At(animTime, feel.ReduceMotion));
            isNorm = true;
        }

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
            uint shownId = wade.InSpring || restClip is not null || !body.Pose.ShowsRod || ((footing.Aboard || riding) && !action.IsActive)
                ? 0U
                : (action.IsActive && action.EquippedItemId != 0U ? action.EquippedItemId : activeItem.ItemId);
            CompiledItemVectorArt? equipped = null;
            if (shownId != 0U)
            {
                _ = art.TryGetItem(shownId, out equipped);
            }

            if (acting)
            {
                (equipped, shownId) = ActTool.Of(art, views.Inventory.Items.Rules, action.Kind, shownId, ActorMotion.BagBuildTool(views.Inventory), VectorRigRenderer.IsMirrored(dir8));
            }

            VisualEquipmentLoadout loadout = WornLoadout.Of(views.Inventory, (ushort)shownId, activeItem.UpgradeLevel, views.Inventory.Items.Rules.Enchantments.GetGlow(activeItem.Enchantments).Pack());
            if (acting)
            {
                loadout = ActTool.Holding(loadout, shownId);
            }

            FigureFrame frame = motion.Pose(new FigureMoment(LocalActorTrackKey, rig, clip, rowing ? boat.Stroke : eval, isNorm || rowing, velocity, animTime)
            {
                Facing = facing,
                Feel = feel,
                Low = plain,
                OnFoot = !downed && !carried && !isFlying && jumpHeight <= 1.5f && restClip is null && !body.Posed,
                MayWait = true,
                Hero = true,
                Breathes = true,
                Flying = isFlying,
                KneeSink = air.Riders.Knees(LocalActorTrackKey, animTime, feel.ReduceMotion),
                Down = downed,
                Held = body.Pose.Clip,
                Blow = CapeBlow.Radians(views.Terrain.ChunkWorld, footPos, motion.Wind, wade.IsWading),
                Mirrored = VectorRigRenderer.IsMirrored(dir8),
                HitFlash = own.Combat.Pose.HitFlashTimer,
                BlowShare = impact.BlowShareOnHero,
                LegsClip = legs,
                LegsTime = legsTime,
                Upright = acting && feel.ReduceMotion,
            });
            ActorMotion.DrawBehindFigure(batch, entityPos, own.Combat.Pose.Action);
            float glyphTime = feel.ReduceMotion || plain ? 0f : animTime;
            SignLevels levels = signs.Of(LocalActorTrackKey, localVfx);
            if (!downed)
            {
                ActorStatusPainter.DrawBehind(batch, stand + jumpOffset, col.Radius, rig.WorldHeight, in levels, glyphTime, 1UL);
            }

            bool carriedOff = downed || riding || footing.Aboard;
            Vector2 soles = stand + jumpOffset + lean;
            CloudScene cloud = default;
            if (carriedOff)
            {
                air.Riders.Forget(LocalActorTrackKey);
            }
            else
            {
                cloud = air.Riders.Step(LocalActorTrackKey, isFlying, soles, velocity, animTime, feel, plain, moment.Light);
                lean.Y += cloud.Dip;
            }

            bool tinted = wade.IsWading && !suppressWade && !boat.ShowsHull;
            air.Clouds.DrawBehind(batch, in cloud);
            int bodyMark = WadingRenderer.BeginBody(batch, tinted);
            VectorRigRenderer.DrawEntityRig(
                batch,
                rig,
                mounted.Mount is not null
                    ? mounted.RiderFoot + lean
                    : stand + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink) + lean,
                dir8,
                frame.Clip,
                frame.Time,
                frame.Normalized,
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
                layers: frame.Layers,
                reduceFlashes: feel.ReduceFlashes,
                heldTipAngle: body.TipAngle,
                heldTip: _rodTip,
                heldBend: body.Pose.Bend);
            air.Clouds.DrawFront(batch, in cloud);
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
            ActorFeedbackRenderer.DrawEatFeedback(batch, stand + jumpOffset, dir8, own.Combat.Needs.EatProgress, animTime);
        }

        BoatPresenter.DrawFront(batch, in boat, views.Terrain.ChunkWorld);
        MountPresenter.DrawFront(batch, in mounted);
        // What is held up sinks with a wader and rises with a jump.
        Vector2 standing = entityPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink);
        FishingPresenter.Draw(batch, art, in fishing, rodTip, standing, ItemRarities.Of(views.Inventory.Items.Rules, fishing.ItemId));
        FishingPresenter.DrawBiteMark(batch, in fishing, standing);
        this.Catch = CatchCard.Of(in fishing, standing) is { } card ? card with { IsPerfect = line.IsPerfect, Grams = line.Grams, IsRecord = line.IsRecord } : null;
    }
}
