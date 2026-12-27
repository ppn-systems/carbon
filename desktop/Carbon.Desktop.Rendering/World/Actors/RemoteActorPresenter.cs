// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Actors.Motion;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Atmospherics;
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
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws one replicated entity: another player, a villager, a monster, a pet, a shot or ground loot (SRP).</summary>
internal sealed class RemoteActorPresenter(IVectorArtLibrary? art, FigureAnimator motion, JumpMotionTracker jumpMotion, JumpDustVfx jumpDust, LootDropTracker loot, MountChoreography mounts, BoatChoreography boats, ActContactEffects acts, MonsterSpectacle spectacle)
{
    private const string DownedClip = "downed";
    private const string WalkClip = "walk";

    private readonly HeldTip _rodTip = new();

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
        float r = footing.BodyRadius;
        float jumpHeight = footing.Jump;
        Vector2 footPos = footing.Foot;
        Vector2 jumpOffset = new(0f, -jumpHeight);
        Vector2 facing = ActorClipResolver.Facing(in remote);
        bool atOnce = remote.AttackAnimRemaining > 0f || remote.Attack.IsActive || remote.HitFlashRemaining > 0f;
        Direction8 dir8 = (remote.VisualEffects & ActorVisualEffectMask.Preparing) != 0
            ? Direction8.South
            : motion.Face(remote.NetworkId, facing, atOnce, feel.ReduceMotion, animTime);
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
            CompiledItemVectorArt? remoteWeapon = null;
            RigOverlay overlays = RigOverlay.None;
            VisualEquipmentLoadout remoteLoadout = default;
            string clip = moving && !footing.Aboard && !remoteRiding ? WalkClip : "idle";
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
                    footing.Aboard || remoteRiding ? (ushort)0 : remote.EquippedWeaponId,
                    remote.WeaponUpgradeLevel,
                    remote.WeaponEnchantLines,
                    WorldActorRenderer.ArmorFxOf(in remote));
                if (remote.EquippedWeaponId != 0 && !footing.Aboard && !remoteRiding)
                {
                    _ = art.TryGetItem(remote.EquippedWeaponId, out remoteWeapon);
                    if (PlayerLightResolver.TryGetItemLightSpec(world, remote.EquippedWeaponId, out float lightRadius, out ColorRgba lightColor, out float lightIntensity, out bool lightFlicker))
                    {
                        float flicker = lightFlicker && !feel.ReduceFlashes
                            ? 0.94f + (0.06f * MathF.Sin((animTime * 11.5f) + (remote.NetworkId % 17))) + (0.03f * MathF.Cos((animTime * 17.3f) + (remote.NetworkId % 13)))
                            : 1f;
                        lights.Add(new PointLight(remote.Position + new Vector2(0f, -14f), lightRadius * flicker, lightColor, lightIntensity * flicker));
                    }
                }

                if (IsDead(in remote))
                {
                    clip = DownedClip;
                    norm = true;
                    eval = 1f;
                }
                else if (attacking && !body.Posed && ActPicture.IsShown(remote.ActiveActionKind, moving, footing.Aboard || remoteRiding || wade.State != SwimState.Walking))
                {
                    remoteAction = new ActionState(
                        remote.ActiveActionKind,
                        MathF.Max(0.05f, remote.AttackAnimDuration),
                        remote.AttackAnimRemaining,
                        facing,
                        ActPicture.IsAct(remote.ActiveActionKind) ? remote.ActItemId : remote.EquippedWeaponId,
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

                if (!norm && mounted.RiderClip is { } riderClip)
                {
                    clip = riderClip;
                }

                if (!norm && boat.SailorClip is { } sailorClip)
                {
                    clip = sailorClip;
                    norm = boat.SailorFollowsStroke;
                    eval = norm ? boat.Stroke : eval;
                }

                if ((vfx & ActorVisualEffectMask.Preparing) != 0 && !norm && !remoteRiding && !footing.Aboard && JourneyPose.Fits(rig))
                {
                    (clip, eval, norm) = (JourneyPose.Clip, JourneyPose.At(animTime, feel.ReduceMotion), true);
                }

                if ((vfx & ActorVisualEffectMask.WarHaste) != 0)
                {
                    overlays |= RigOverlay.Rage | WorldActorRenderer.StillOverlay(feel);
                }
            }
            else if (remote.Kind == EntityKind.Npc)
            {
                overlays = isNight ? RigOverlay.AfterDark : RigOverlay.None;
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

                (clip, eval, norm) = PetPose.Over(MonsterClip.Of(in remote, rig, animTime, jumpHeight), remote.Posture, rig, dir8, feel.ReduceMotion);
                if (staged && stage.Clip is string stageClip)
                {
                    (clip, eval, norm) = (stageClip, stage.ClipProgress, true);
                }

                // Night, rank, boss phase and rage are painted on the rig (eyes, outline, head mark, palette, flames), never as lights.
                overlays = (isNight && remote.Kind == EntityKind.Monster ? RigOverlay.NightGlow : RigOverlay.None) |
                           RigRankLook.Lasting(remote.Rank, rig.IsElite, remote.CurrentHealth, remote.MaxHealth, fallen: false) |
                           ((vfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage : RigOverlay.None) |
                           (remote.Kind == EntityKind.Monster ? RigOverlay.HostileEyes : RigOverlay.None) |
                           WorldActorRenderer.StillOverlay(feel);
                if (remote.Attack.IsActive)
                {
                    trembleX = MonsterAttackAnimator.WindupTrembleOffset(rig.WindupTremble, remote.Attack, animTime);
                }
            }

            // Everybody but the villagers breathes at their own speed.
            if (!norm && clip == ActorClipResolver.IdleClip && remote.Kind != EntityKind.Npc)
            {
                eval = Waiting.Breath(remote.NetworkId, animTime);
            }

            if (!norm && remote.Kind is EntityKind.Monster or EntityKind.Npc)
            {
                eval = WorldActorRenderer.IdleTime(feel, clip, eval);
            }

            bool acting = remoteAction.IsActive && ActPicture.IsAct(remoteAction.Kind);
            CompiledVectorAnimation? legs = null;
            float legsTime = 0f;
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

            float remoteRunLean = 0f;
            float remoteLegSwing = 1f;
            if (rig is not null && !norm && clip == WalkClip)
            {
                Gait gait = remote.Kind is EntityKind.Monster or EntityKind.Pet
                    ? motion.GaitOf(world.Monsters.Current, remote.ArchetypeId, ActorClipResolver.DrawnHeight(rig, in remote))
                    : default;
                LocomotionSample stride = motion.Walk(remote.NetworkId, rig, remote.Velocity, animTime, in gait);
                (clip, eval, remoteRunLean, remoteLegSwing) = (stride.Clip, stride.Time, stride.RunLean, stride.LegSwing);
            }

            if (body.Pose.Clip is { } holding)
            {
                clip = holding;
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

                // Monster hurt recoil: knocked back along -facing and squashed; bosses take 40% amplitude.
                float hurtAmplitude = remote.Kind == EntityKind.Monster && remote.Rank == MonsterRank.Boss ? 0.4f : 1f;
                float hurtWeight = remoteDead ? 0f : ActorMotion.HurtLayerWeight(remote.HitFlashRemaining, remote.Attack.IsActive ? hurtAmplitude * MonsterHurtPose.MidSwingAmplitude : hurtAmplitude);
                (Vector2 hurtOffset, Vector2? hurtSquash) = remote.Kind == EntityKind.Monster && !remote.Attack.IsActive
                    ? HurtRecoil.Sample(remote.HitFlashRemaining, hurtAmplitude, facing, feel.ReduceMotion)
                    : (Vector2.Zero, null);

                float drawnHeight = ActorClipResolver.DrawnHeight(rig, in remote);
                bool onFoot = !remoteDead && !remoteRiding && !footing.Aboard && !arriving && jumpHeight <= 1.5f && wade.State == SwimState.Walking && !body.Posed;
                // A villager sets off and halts with weight but keeps its own loops while it stands.
                RigPoseLayers bearing = motion.Bear(new Stance(remote.NetworkId, rig, remote.Velocity, animTime)
                {
                    OnFoot = onFoot,
                    Idle = remote.Kind != EntityKind.Npc && onFoot && !moving && !norm && clip == ActorClipResolver.IdleClip && remote.HitFlashRemaining <= 0f && !remote.Attack.IsActive,
                    Hero = remote.Kind == EntityKind.Player,
                    ReduceMotion = feel.ReduceMotion,
                    Low = plain,
                });
                RigPoseLayers remoteSecondary = motion.Swing(
                    remote.NetworkId, rig, remoteDead ? 0f : ActorMotion.ForwardSpeed(remote.Velocity, facing), animTime,
                    CapeBlow.Radians(world.ChunkWorld, footPos, motion.Wind, wade.IsWading), VectorRigRenderer.IsMirrored(dir8));
                ActorMotion.DrawBehindFigure(batch, remote.Position, in remoteAction);
                float glyphTime = feel.ReduceMotion || plain ? 0f : animTime;
                float figureHeight = drawnHeight * spawnScale;
                SignLevels levels = remoteDead || arriving ? default : signs.Of(remote.NetworkId, vfx);
                if (!remoteDead && !arriving)
                {
                    ActorStatusPainter.DrawBehind(batch, stand + jumpOffset, r, figureHeight, in levels, glyphTime, remote.NetworkId);
                }

                Vector2 figureFoot = (mounted.Mount is not null ? mounted.RiderFoot : stand + jumpOffset + new Vector2(0f, boat.ShowsHull || suppressWade ? 0f : wade.Sink)) + hurtOffset + new Vector2(trembleX, 0f) + (remoteAction.IsActive ? ActorClipResolver.AttackLean(in remoteAction) : Vector2.Zero);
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
                    clip,
                    eval,
                    norm,
                    drawnHeight * spawnScale,
                    flash,
                    equippedItem: remoteWeapon,
                    action: remoteAction,
                    swingTimer: body.Posed ? 0f : ActPicture.SwingSeconds(remote.ActiveActionKind, remoteAction.IsActive, remote.AttackAnimRemaining),
                    palette: palette,
                    equipment: remoteLoadout,
                    art: art,
                    overlays: overlays,
                    overlayTime: animTime + (remote.NetworkId % 11 * 0.37f),
                    jumpPose: jumpPose,
                    tilt: mounted.RiderTilt,
                    opacity: spawnOpacity,
                    extraStretch: staged ? posed.Scale * (hurtSquash ?? Vector2.One) : hurtSquash,
                    layers: ActorMotion.WithHit(motion.Show(remote.NetworkId, rig, clip, eval, norm, animTime) with
                    {
                        RunLean = remoteRunLean,
                        LegSwing = remoteLegSwing,
                        SinkPixels = bearing.SinkPixels,
                        LeanRadians = bearing.LeanRadians,
                        Gesture = bearing.Gesture,
                        GestureTime = bearing.GestureTime,
                        GestureWeight = bearing.GestureWeight,
                        HurtWeight = hurtWeight,
                        CapeRadians = remoteSecondary.CapeRadians,
                        TailRadians = remoteSecondary.TailRadians,
                        LegsClip = legs,
                        LegsTime = legsTime,
                        Upright = acting && feel.ReduceMotion,
                    }, remote.HitFlashRemaining, remoteDead),
                    reduceFlashes: feel.ReduceFlashes,
                    heldTipAngle: body.TipAngle,
                    heldTip: _rodTip,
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
                return;
            }
        }

        batch.FillCircle(remote.Position + jumpOffset, r, new ColorRgba(250, 204, 21, 255));
        SignLevels plainLevels = signs.Of(remote.NetworkId, vfx);
        ActorStatusPainter.DrawBehind(batch, footPos + jumpOffset, r, r * 2f, in plainLevels, animTime, remote.NetworkId);
        ActorStatusPainter.Draw(batch, footPos + jumpOffset, r, r * 2f, in plainLevels, animTime, remote.NetworkId);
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
