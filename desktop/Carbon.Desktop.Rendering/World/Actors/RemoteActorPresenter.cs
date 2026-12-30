// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Festivals;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws one replicated entity: another player, a villager, a monster, a pet, a shot or ground loot (SRP).</summary>
internal sealed class RemoteActorPresenter(IVectorArtLibrary? art, FigureAnimator motion, JumpMotionTracker jumpMotion, JumpDustVfx jumpDust, LootDropTracker loot, MountChoreography mounts, BoatChoreography boats, ActContactEffects acts, MonsterSpectacle spectacle)
{
    private readonly HeldTip _rodTip = new();
    private readonly HeadSeat _headSeat = new(FestivalHat.BrimShare);

    /// <summary>Gets where the head of the last figure drawn carries a hat, or <see langword="null"/>.</summary>
    public Vector2? HeadSeat => _headSeat.Position;

    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        List<PointLight> lights,
        float animTime,
        bool plain,
        bool isNight,
        BodySigns signs)
    {
        _headSeat.Clear();
        if (remote.Kind == EntityKind.Projectile)
        {
            ProjectileRenderer.Draw(batch, in remote, lights, animTime, new ShotSettings(plain, feel.ReduceFlashes, feel.ReduceMotion));
            return;
        }

        if (remote.Kind == EntityKind.LootDrop)
        {
            this.DrawLoot(batch, world, in remote, lights, feel, plain, animTime);
            return;
        }

        ActorFooting footing = ActorFooting.Remote(world, in remote, art);
        if (footing.InBed && this.DrawSleeper(batch, world, in remote, feel, animTime))
        {
            return;
        }

        float r = footing.BodyRadius;
        float jumpHeight = footing.Jump;
        Vector2 footPos = footing.Foot;
        Vector2 jumpOffset = new(0f, -jumpHeight);
        Vector2 facing = ActorClipResolver.Facing(in remote);
        bool preparing = (remote.VisualEffects & ActorVisualEffectMask.Preparing) != 0;
        Direction8 dir8 = preparing ? Direction8.South : motion.Face(in remote, feel.ReduceMotion, animTime);
        bool moving = ActorGait.IsDrawnWalking(remote.Velocity);
        bool attacking = remote.AttackAnimRemaining > 0f;
        float sessionFlash = remote.HitFlashRemaining > 0f ? Math.Clamp(remote.HitFlashRemaining / HurtWindow.Seconds, 0f, 0.8f) : 0f;
        float flash = feel.ScaleFlash(MathF.Max(sessionFlash, impact.FlashFor(remote.NetworkId) * 0.9f));

        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && ActorFooting.TryRig(world, in remote, art, out rig, out palette);
        uint wadeSeed = (uint)remote.NetworkId;
        WadingRenderer.Wade wade = footing.Wade;
        bool remoteRiding = footing.IsRiding;
        CastScene fishing = default;
        if (remote.Kind == EntityKind.Player && remote.Cast.Cast != SeenCast.None)
        {
            bool hasRod = SeenAngler.HoldsRod(world, in remote, in footing);
            fishing = CastDirector.OfAnother(remote.Cast, remote.Position, world.ChunkWorld.TileSize, hasRod, feel, animTime);
        }

        CastBody body = CastBody.OfAnother(in fishing, remote.Position, moving);
        dir8 = body.Facing(dir8);
        bool suppressWade = footing.ClearOfWater;
        WaterFeel water = new(feel.ReduceMotion, feel.ReduceFlashes, plain);
        MountScene mounted = default;
        if (remote.Kind == EntityKind.Player)
        {
            RiderMoment rider = new(remote.NetworkId, footing.Mount, footPos + jumpOffset, dir8, remote.Velocity, attacking, remote.VisualEffects, (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f) && footing.CanGetOnOrOff);
            mounted = mounts.Prepare(in rider, feel, batch.MinLineThickness > 0f, animTime);
        }

        BoatScene boat = default;
        if (remote.Kind == EntityKind.Player)
        {
            BoatSailor sailor = new(remote.NetworkId, footing.Boat, footPos, dir8, remote.Velocity);
            boat = boats.Prepare(in sailor, feel, batch.MinLineThickness > 0f, animTime);
        }

        Vector2 stand = boat.Boat is not null ? boat.SailorFoot : footPos;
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
                HeldItemLight.Add(lights, world, in remote, feel, animTime);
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
                clip = ActClips.Of(remoteAction.Kind, toward, ActSpot.IsChest(world.ChunkWorld, remote.Position, facing)) ?? clip;
                (remoteWeapon, uint toolId) = ActTool.Of(art, world.Items.Rules, remoteAction.Kind, remoteAction.EquippedItemId, 0U, VectorRigRenderer.IsMirrored(toward));
                remoteLoadout = ActTool.Holding(remoteLoadout, toolId);
                (legs, legsTime) = ActLegs.Of(
                    rig, motion, remote.NetworkId, remoteAction.Kind, ActLegs.Seat(mounted.RiderClip, footing.Aboard, boat.SailorClip),
                    moving && wade.State == SwimState.Walking, remote.Velocity, animTime);
            }

            if (remote.Kind == EntityKind.Player)
            {
                ActionState worked = acting ? remoteAction : default;
                acts.Observe(remote.NetworkId, in worked, world, footPos, facing, !plain && !feel.ReduceMotion);
            }

            if (!body.Pose.ShowsRod)
            {
                remoteWeapon = null;
                remoteLoadout = remoteLoadout with { WeaponId = 0 };
            }

            if (rig is not null)
            {
                bool remoteDead = IsDead(in remote);
                bool suppressRemoteArms = remoteDead || remoteAction.IsActive || attacking || remote.Attack.IsActive;
                JumpVisualState jumpPose = remoteDead
                    ? default
                    : jumpMotion.Sample(remote.NetworkId, jumpHeight, animTime, footPos, r, wade.IsWading, suppressRemoteArms, jumpDust);
                if (remoteRiding)
                {
                    jumpPose = default;
                }

                // Live monsters fade and scale in over MonsterSpawnPose.DurationSeconds after they enter view.
                // An arrival takes the place of that fade.
                (float spawnOpacity, float spawnScale) = remote.Kind == EntityKind.Monster && !arriving
                    ? MonsterSpawnPose.Sample(remote.SpawnAgeSeconds)
                    : (posed.Opacity, 1f);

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
                    LegsClip = legs,
                    LegsTime = legsTime,
                    Upright = acting && feel.ReduceMotion,
                };
                FigureFrame frame = this.Pose(world, in remote, impact, footPos, wade.IsWading, in moment);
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

                int veil = arriving ? batch.BeginVeil() : 0;
                bool tinted = wade.IsWading && !suppressWade && !boat.ShowsHull && !arriving;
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
                if (remote.Kind == EntityKind.Monster && !arriving)
                {
                    // What a strike sends from the hands lies over its maker (ADR-158).
                    StrikeBurstRenderer.DrawHands(batch, figureFoot, drawnHeight * spawnScale, remote.Attack, MonsterAttackAnimator.DrawsBow(rig), feel.ReduceMotion);
                }

                Vector2 rodTip = _rodTip.Position ?? (remote.Position + new Vector2(0f, -20f));
                if (tinted)
                {
                    WadingRenderer.DrawFront(batch, bodyMark, art, world.ChunkWorld.TileSize, footPos, in wade, remote.Velocity, dir8, animTime, wadeSeed, water);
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

                BoatPresenter.DrawFront(batch, in boat, world.ChunkWorld);
                MountPresenter.DrawFront(batch, in mounted);

                if (!remoteDead && !arriving)
                {
                    ActorStatusPainter.Draw(batch, stand + jumpOffset, r, figureHeight, in levels, glyphTime, remote.NetworkId);
                }

                // What is held up sinks with a wader and rises with a jump.
                Vector2 standing = remote.Position + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink);
                FishingPresenter.Draw(batch, art, in fishing, rodTip, standing, ItemRarities.Of(world.Items.Rules, fishing.ItemId));
                if (footing.Rest != RestMode.None)
                {
                    ActorFeedbackRenderer.DrawRestFeedback(batch, footPos, footing.Rest, animTime);
                }

                return;
            }
        }

        DrawDisc(batch, in remote, footPos, jumpOffset, r, signs, animTime);
    }

    // What the snapshot and the blows taken add to the moment before the figure is posed.
    private FigureFrame Pose(
        IWorldReadModel world,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        Vector2 footPos,
        bool wading,
        in FigureMoment moment)
    {
        // Bosses give way less, and a strike that is under way keeps its timing (ADR-179 D8).
        float hurtAmplitude = remote.Kind == EntityKind.Monster && remote.Rank == MonsterRank.Boss ? 0.4f : 1f;
        (bool own, float share) = impact.BlowOn(remote.NetworkId);
        return motion.Pose(moment with
        {
            Gait = motion.GaitOf(world.Monsters.Current, in remote, moment.Rig),
            MayWait = remote.Kind != EntityKind.Npc && !remote.Attack.IsActive,
            Hero = remote.Kind == EntityKind.Player,
            Breathes = remote.Kind != EntityKind.Npc,
            HoldsStill = remote.Kind is EntityKind.Monster or EntityKind.Npc,
            Down = IsDead(in remote),
            Blow = CapeBlow.Radians(world.ChunkWorld, footPos, motion.Wind, wading),
            HitFlash = remote.HitFlashRemaining,
            BlowAway = own ? remote.Position - world.LocalPlayerInterpolatedPosition : default,
            BlowShare = share,
            Shoves = remote.Kind == EntityKind.Monster && !remote.Attack.IsActive,
            Seen = Sighting.Of(world, in remote),
            Posture = remote.Posture,
            HurtAmplitude = remote.Attack.IsActive ? hurtAmplitude * MonsterHurtPose.MidSwingAmplitude : hurtAmplitude,
        });
    }

    // Stands for a body that has no rig.
    private static void DrawDisc(
        GeometryBatch batch, in RemoteEntityView remote, Vector2 footPos, Vector2 jumpOffset, float radius, BodySigns signs, float animTime)
    {
        batch.FillCircle(remote.Position + jumpOffset, radius, new ColorRgba(250, 204, 21, 255));
        SignLevels levels = signs.Of(remote.NetworkId, remote.VisualEffects);
        ActorStatusPainter.DrawBehind(batch, footPos + jumpOffset, radius, radius * 2f, in levels, animTime, remote.NetworkId);
        ActorStatusPainter.Draw(batch, footPos + jumpOffset, radius, radius * 2f, in levels, animTime, remote.NetworkId);
    }

    // A player in a bed is drawn there, with nothing in hand and nothing worn over the blanket (ADR-206 D2).
    private bool DrawSleeper(
        GeometryBatch batch, IWorldReadModel world, in RemoteEntityView remote, ImpactFeelOptions feel, float animTime)
    {
        if (art is null || !CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out CompiledVectorRig? rig, out CharacterPalette palette))
        {
            return false;
        }

        Vector2 bodyFoot = remote.Rest.Body + new Vector2(0f, remote.Radius > 0f ? remote.Radius : 7f);
        SleeperPainter.Draw(batch, art, rig!, palette, remote.Rest, bodyFoot, world.ChunkWorld.TileSize, feel.ReduceMotion ? 0f : animTime);
        SleeperPainter.DrawSigns(batch, remote.Rest, world.ChunkWorld.TileSize, animTime);
        return true;
    }

    // A dead player lies where they fell until they respawn (ADR-031).
    internal static bool IsDead(in RemoteEntityView remote) =>
        remote.Kind == EntityKind.Player && remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;

    // The item, its beam and what glints around it; the marks under it are on the ground already.
    private void DrawLoot(GeometryBatch batch, IWorldReadModel world, in RemoteEntityView remote, List<PointLight> lights, ImpactFeelOptions feel, bool plain, float animTime)
    {
        LootLook look = LootLook.Of(world.Items.Rules, in remote, loot, animTime, feel, plain);
        LootDropRenderer.Draw(batch, art, in remote, in look);

        // A rare beam lights the ground around it at night.
        (float _, float height) = LootDropRenderer.BeamOf(look.Rarity);
        if (height > 0f && !remote.IsLootLocked && look.Pose.Beam > 0f)
        {
            ColorRgba glow = RarityPalette.Of(look.Rarity);
            lights.Add(new PointLight(remote.Position + new Vector2(0f, -height * 0.25f), height * 1.6f * look.Pose.Beam, glow, 0.35f));
        }
    }
}
