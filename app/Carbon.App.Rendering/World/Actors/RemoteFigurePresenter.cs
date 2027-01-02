// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Combat;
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
using Carbon.App.Rendering.World.Festivals;
using Carbon.App.Rendering.World.Fishing;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Animation.Poses.Arrivals;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.App.VectorArt.Rendering.Rigs;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>Draws the rigged figure of a replicated entity, with what carries it, wets it and shows on it.</summary>
internal sealed class RemoteFigurePresenter(
    IVectorArtLibrary? art,
    FigureAnimator motion,
    AirTrack air,
    PlayerCarriers carriers,
    ActContactEffects acts,
    MonsterSpectacle spectacle,
    BodySigns signs)
{
    private readonly HeldTip _rodTip = new();
    private readonly HeadSeat _headSeat = new(FestivalHat.BrimShare);

    /// <summary>Gets where the head of the last figure drawn carries a hat, or <see langword="null"/>.</summary>
    public Vector2? HeadSeat => _headSeat.Position;

    /// <summary>Forgets the head of the figure drawn before, for what is drawn by another.</summary>
    public void ForgetHeadSeat() => _headSeat.Clear();

    /// <summary>
    /// Draws what stands behind a figure and then the figure. Returns <see langword="false"/> for a body that has no rig, with
    /// only what stands behind it drawn.
    /// </summary>
    public bool Draw(
        GeometryBatch batch,
        in FigureViews views,
        IWorldCombatView combat,
        in FootedActor actor,
        ImpactPresenter impact,
        List<PointLight> lights,
        in DrawMoment drawn)
    {
        (ImpactFeelOptions feel, float animTime, bool plain, bool isNight) = (drawn.Feel, drawn.Time, drawn.Plain, drawn.IsNight);
        ref readonly RemoteEntityView remote = ref actor.Remote;
        bool remoteDead = RemoteActorPresenter.IsDead(in remote);
        bool flying = remote.Kind == EntityKind.Player && !remoteDead && air.Riders.ReadFlight(remote.NetworkId, remote.JumpHeight, animTime);
        ActorFooting footing = flying ? FlightClouds.Aloft(in actor.Footing) : actor.Footing;
        float r = footing.BodyRadius;
        float jumpHeight = footing.Jump;
        Vector2 footPos = footing.Foot;
        Vector2 jumpOffset = new(0f, -jumpHeight - (flying ? FlightClouds.Bob(remote.NetworkId, animTime, feel.ReduceMotion) : 0f));
        Vector2 facing = ActorClipResolver.Facing(in remote);
        bool preparing = (remote.VisualEffects & ActorVisualEffectMask.Preparing) != 0;
        Direction8 dir8 = preparing ? Direction8.South : motion.Face(in remote, feel.ReduceMotion, animTime);
        bool moving = !flying && ActorGait.IsDrawnWalking(remote.Velocity);
        bool attacking = remote.AttackAnimRemaining > 0f;
        float sessionFlash = remote.HitFlashRemaining > 0f ? Math.Clamp(remote.HitFlashRemaining / HurtWindow.Seconds, 0f, 0.8f) : 0f;
        float flash = feel.ScaleFlash(MathF.Max(sessionFlash, impact.FlashFor(remote.NetworkId) * 0.9f));

        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && ActorFooting.TryRig(views.Profile, in remote, art, out rig, out palette);
        uint wadeSeed = (uint)remote.NetworkId;
        WadingRenderer.Wade wade = LavaSwim.Posed(footing.Wade, in remote, animTime, feel.ReduceMotion);
        bool remoteRiding = footing.IsRiding;
        CastScene fishing = default;
        if (remote.Kind == EntityKind.Player && remote.Cast.Cast != SeenCast.None)
        {
            bool hasRod = SeenAngler.HoldsRod(views.Inventory, in remote, in footing);
            fishing = CastDirector.OfAnother(remote.Cast, remote.Position, views.Terrain.ChunkWorld.TileSize, hasRod, feel, animTime);
        }

        CastBody body = CastBody.OfAnother(in fishing, remote.Position, moving);
        dir8 = body.Facing(dir8);
        bool suppressWade = footing.ClearOfWater;
        WaterFeel water = new(feel.ReduceMotion, feel.ReduceFlashes, plain);
        Carriage carriage = default;
        if (remote.Kind == EntityKind.Player)
        {
            RiderMoment rider = new(remote.NetworkId, footing.Mount, footPos + jumpOffset, dir8, remote.Velocity, attacking, remote.VisualEffects, (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f) && footing.CanGetOnOrOff);
            BoatSailor sailor = new(remote.NetworkId, footing.Boat, footPos, dir8, remote.Velocity);
            carriage = carriers.Prepare(in rider, in sailor, feel, batch.MinLineThickness > 0f, animTime);
        }

        MountScene mounted = carriage.Mounted;
        BoatScene boat = carriage.Boat;
        Vector2 stand = boat.Boat is not null ? boat.SailorFoot : footPos;
        PlayerCarriers.DrawBehind(batch, in carriage, views.Terrain.ChunkWorld);

        if (mounted.Mount is null && !boat.ShowsHull && wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, remote.Velocity, animTime, wadeSeed, water);
        }

        // While it arrives or rears, the spectacle says how the figure stands.
        ArrivalFigure stage = default;
        bool staged = remote.Kind == EntityKind.Monster && spectacle.TryGet(remote.NetworkId, out stage);
        ArrivalFrame posed = staged ? stage.Frame : ArrivalFrame.Standing;
        bool arriving = staged && ArrivalBeats.IsArriving(remote.Rank, remote.ArrivalSeconds);
        ActorVisualEffectMask vfx = remote.VisualEffects;
        if (art is not null && hasRig && rig is not null)
        {
            if (remote.Kind == EntityKind.Player && remote.EquippedWeaponId != 0 && !footing.Aboard && !remoteRiding && !wade.InSpring)
            {
                HeldItemLight.Add(lights, views.Inventory, in remote, feel, animTime);
            }

            RemoteStance stance = remote.Kind switch
            {
                EntityKind.Player => RemoteStance.OfPlayer(art, rig, in remote, in footing, in mounted, in boat, body.Posed, moving, feel, animTime),
                EntityKind.Npc => RemoteStance.OfVillager(in remote, moving, jumpHeight, isNight, animTime),
                EntityKind.Monster or EntityKind.Pet or EntityKind.Projectile or EntityKind.LootDrop or _ =>
                    RemoteStance.OfBeast(art, rig, in remote, dir8, jumpHeight, isNight, feel, animTime),
            };
            (string clip, float eval, bool norm) = (stance.Clip, stance.Time, stance.IsNormalized);
            VisualEquipmentLoadout remoteLoadout = stance.Loadout;
            CompiledItemVectorArt? remoteWeapon = stance.Weapon;
            ActionState remoteAction = stance.Action;
            if (staged && remote.Kind is EntityKind.Monster && stage.Clip is string stageClip)
            {
                (clip, eval, norm) = (stageClip, stage.ClipProgress, true);
            }

            bool acting = remoteAction.IsActive && ActPicture.IsAct(remoteAction.Kind);
            (CompiledVectorAnimation? legs, float legsTime) = (null, 0f);
            if (acting && rig is not null)
            {
                Direction8 toward = DirectionExtensions.FromVector(facing, Direction8.South);
                clip = ActClips.Of(remoteAction.Kind, toward, ActSpot.IsChest(views.Terrain.ChunkWorld, remote.Position, facing)) ?? clip;
                (remoteWeapon, uint toolId) = ActTool.Of(art, views.Inventory.Items.Rules, remoteAction.Kind, remoteAction.EquippedItemId, 0U, VectorRigRenderer.IsMirrored(toward));
                remoteLoadout = ActTool.Holding(remoteLoadout, toolId);
                (legs, legsTime) = ActLegs.Of(
                    rig, motion, remote.NetworkId, remoteAction.Kind, ActLegs.Seat(mounted.RiderClip, footing.Aboard, boat.SailorClip),
                    moving && wade.State == SwimState.Walking, remote.Velocity, animTime);
            }

            if (remote.Kind == EntityKind.Player)
            {
                ActionState worked = acting ? remoteAction : default;
                acts.Observe(remote.NetworkId, in worked, views.Terrain, footPos, facing, !plain && !feel.ReduceMotion);
            }

            if (!body.Pose.ShowsRod)
            {
                remoteWeapon = null;
                remoteLoadout = remoteLoadout with { WeaponId = 0 };
            }

            if (rig is not null)
            {
                bool suppressRemoteArms = remoteDead || remoteAction.IsActive || attacking || remote.Attack.IsActive;
                bool noJump = remoteDead || air.Riders.KeepsFromJumping(remote.NetworkId);
                if (noJump && !remoteDead)
                {
                    air.Motion.ClearTrack(remote.NetworkId);
                }

                JumpVisualState jumpPose = noJump
                    ? default
                    : air.Motion.Sample(remote.NetworkId, jumpHeight, animTime, footPos, r, wade.IsWading, suppressRemoteArms, air.Dust);
                if (remoteRiding)
                {
                    jumpPose = default;
                }

                // Live monsters fade and scale in over MonsterSpawnPose.DurationSeconds after they enter view.
                // An arrival takes the place of that fade.
                (float spawnOpacity, float spawnScale) = remote.Kind == EntityKind.Monster && !arriving
                    ? MonsterSpawnPose.Sample(remote.SpawnAgeSeconds)
                    : (posed.Opacity, 1f);

                // A shade that nobody has struck is lost in the dark.
                if (rig.Markers.ShineInDark && (vfx & ActorVisualEffectMask.Hidden) != 0)
                {
                    spawnOpacity *= NightEyes.BodyOpacity(
                        Vector2.Distance(remote.Position, views.Terrain.LocalPlayerInterpolatedPosition), remote.Attack.IsActive);
                }

                // Gear cannot fade with the figure, so a figure that is not opaque shows none.
                if (spawnOpacity < 1f)
                {
                    remoteWeapon = null;
                    remoteLoadout = default;
                }

                float drawnHeight = ActorClipResolver.DrawnHeight(rig, in remote);
                FigureMoment moment = new(remote.NetworkId, rig, clip, eval, norm, remote.Velocity, animTime)
                {
                    Facing = facing,
                    Feel = feel,
                    Low = plain,
                    OnFoot = !remoteDead && !remoteRiding && !footing.Aboard && !arriving && !body.Posed && footing.Rest == RestMode.None
                        && jumpHeight <= 1.5f && wade.State == SwimState.Walking,
                    Held = body.Pose.Clip,
                    Mirrored = VectorRigRenderer.IsMirrored(dir8),
                    Flying = flying,
                    KneeSink = air.Riders.Knees(remote.NetworkId, animTime, feel.ReduceMotion),
                    LegsClip = legs,
                    LegsTime = legsTime,
                    Upright = acting && feel.ReduceMotion,
                };
                FigureFrame frame = this.Pose(views.Terrain, combat, in remote, impact, footPos, wade.IsWading, in moment);

                // One that swims takes no steps and lifts no legs.
                frame = frame with { Clip = LavaSwim.Clip(in wade, frame.Clip) };

                ActorMotion.DrawBehindFigure(batch, remote.Position, in remoteAction);
                float glyphTime = feel.ReduceMotion || plain ? 0f : animTime;
                float figureHeight = drawnHeight * spawnScale;
                SignLevels levels = remoteDead || arriving ? default : signs.Of(remote.NetworkId, vfx);
                if (!remoteDead && !arriving)
                {
                    ActorStatusPainter.DrawBehind(batch, stand + jumpOffset, r, figureHeight, in levels, glyphTime, remote.NetworkId);
                }

                Vector2 seat = mounted.Mount is not null
                    ? mounted.RiderFoot
                    : stand + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink);
                Vector2 lunge = remoteAction.IsActive ? ActorClipResolver.AttackLean(in remoteAction) : Vector2.Zero;
                Vector2 figureFoot = seat + frame.Shove + new Vector2(stance.Tremble, 0f) + lunge;
                figureFoot += posed.Offset + new Vector2(0f, (posed.Sink * drawnHeight) - posed.Lift);
                if (staged)
                {
                    spectacle.Draw(batch, remote.NetworkId, ArrivalLayer.Behind);
                }

                CloudScene cloud = default;
                if (remote.Kind == EntityKind.Player)
                {
                    if (remoteDead || remoteRiding || footing.Aboard)
                    {
                        air.Riders.Forget(remote.NetworkId);
                    }
                    else
                    {
                        cloud = air.Riders.Step(remote.NetworkId, flying, figureFoot, remote.Velocity, animTime, feel, plain, drawn.Light);
                        figureFoot.Y += cloud.Dip;
                    }
                }

                int veil = arriving ? batch.BeginVeil() : 0;
                bool tinted = wade.IsWading && !suppressWade && !boat.ShowsHull && !arriving;
                air.Clouds.DrawBehind(batch, in cloud);
                int bodyMark = WadingRenderer.BeginBody(batch, tinted);
                VectorRigRenderer.DrawEntityRig(
                    batch,
                    rig,
                    figureFoot,
                    dir8,
                    frame.Clip,
                    frame.Time,
                    frame.Normalized,
                    drawnHeight * spawnScale,
                    flash,
                    equippedItem: remoteWeapon,
                    action: remoteAction,
                    swingTimer: body.Posed ? 0f : ActPicture.SwingSeconds(remote.ActiveActionKind, remoteAction.IsActive, remote.AttackAnimRemaining),
                    palette: palette,
                    equipment: remoteLoadout,
                    art: art,
                    overlays: stance.Overlays,
                    overlayTime: animTime + (remote.NetworkId % 11 * 0.37f),
                    jumpPose: jumpPose,
                    tilt: mounted.RiderTilt,
                    opacity: spawnOpacity,
                    extraStretch: staged ? posed.Scale * (frame.Squash ?? Vector2.One) : frame.Squash,
                    layers: frame.Layers,
                    reduceFlashes: feel.ReduceFlashes,
                    heldTipAngle: body.TipAngle,
                    heldTip: _rodTip,
                    headSeat: _headSeat,
                    heldBend: body.Pose.Bend);
                air.Clouds.DrawFront(batch, in cloud);
                if (remote.Kind == EntityKind.Monster && !arriving)
                {
                    // What a strike sends from the hands lies over its maker (ADR-158).
                    StrikeBurstRenderer.DrawHands(batch, figureFoot, drawnHeight * spawnScale, remote.Attack, MonsterAttackAnimator.DrawsBow(rig), feel.ReduceMotion);
                }

                Vector2 rodTip = _rodTip.Position ?? (remote.Position + new Vector2(0f, -20f));
                if (tinted)
                {
                    WadingRenderer.DrawFront(batch, bodyMark, art, views.Terrain.ChunkWorld.TileSize, footPos, in wade, remote.Velocity, dir8, animTime, wadeSeed, water);
                }

                if (arriving)
                {
                    ArrivalVeil.End(batch, veil, in posed, stand.Y, drawnHeight);
                }

                if (remote.Posture.Act == PetAct.Shakes)
                {
                    PetDrops.Draw(batch, figureFoot, drawnHeight, remote.Posture.Seconds, remote.NetworkId, feel.ReduceMotion);
                }

                if (remoteAction.IsActive)
                {
                    WeaponTrailRenderer.Draw(batch, rig, remoteWeapon, footPos + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink), dir8, in remoteAction, remoteLoadout.WeaponUpgradeLevel);
                }

                if (staged)
                {
                    spectacle.Draw(batch, remote.NetworkId, ArrivalLayer.Front);
                }

                PlayerCarriers.DrawFront(batch, in carriage, views.Terrain.ChunkWorld);

                if (!remoteDead && !arriving)
                {
                    ActorStatusPainter.Draw(batch, stand + jumpOffset, r, figureHeight, in levels, glyphTime, remote.NetworkId);
                }

                // What is held up sinks with a wader and rises with a jump.
                Vector2 standing = remote.Position + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink);
                FishingPresenter.Draw(batch, art, in fishing, rodTip, standing, ItemRarities.Of(views.Inventory.Items.Rules, fishing.ItemId));
                if (footing.Rest != RestMode.None)
                {
                    ActorFeedbackRenderer.DrawRestFeedback(batch, footPos, footing.Rest, animTime);
                }

                return true;
            }
        }

        return false;
    }

    // What the snapshot and the blows taken add to the moment before the figure is posed.
    private FigureFrame Pose(
        IWorldTerrainView terrain,
        IWorldCombatView combat,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        Vector2 footPos,
        bool wading,
        in FigureMoment moment)
    {
        // One that stands without breathing waits for nothing either (ADR-231).
        bool still = moment.Rig.Markers.StillWhenIdle;
        // Bosses give way less, and a strike that is under way keeps its timing (ADR-179 D8).
        float hurtAmplitude = remote.Kind == EntityKind.Monster && remote.Rank == MonsterRank.Boss ? 0.4f : 1f;
        (bool own, float share) = impact.BlowOn(remote.NetworkId);
        return motion.Pose(moment with
        {
            Gait = motion.GaitOf(combat.Monsters.Current, in remote, moment.Rig),
            MayWait = remote.Kind != EntityKind.Npc && !remote.Attack.IsActive && !still,
            Hero = remote.Kind == EntityKind.Player,
            Breathes = remote.Kind != EntityKind.Npc && !still,
            HoldsStill = remote.Kind is EntityKind.Monster or EntityKind.Npc,
            Down = RemoteActorPresenter.IsDead(in remote),
            Blow = CapeBlow.Radians(terrain.ChunkWorld, footPos, motion.Wind, wading),
            HitFlash = remote.HitFlashRemaining,
            BlowAway = own ? remote.Position - terrain.LocalPlayerInterpolatedPosition : default,
            BlowShare = share,
            Shoves = remote.Kind == EntityKind.Monster && !remote.Attack.IsActive,
            Seen = Sighting.Of(combat, terrain, in remote),
            Posture = remote.Posture,
            HurtAmplitude = remote.Attack.IsActive ? hurtAmplitude * MonsterHurtPose.MidSwingAmplitude : hurtAmplitude,
        });
    }
}
