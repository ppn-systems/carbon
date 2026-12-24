// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Terrain;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws one replicated entity: another player, a villager, a monster, a pet, a shot or ground loot (SRP).</summary>
internal sealed class RemoteActorPresenter(IVectorArtLibrary? art, ActorAnimationTracker animStates, JumpMotionTracker jumpMotion, JumpDustVfx jumpDust)
{
    private const string DownedClip = "downed";
    private const string WalkClip = "walk";

    private readonly MonsterEffectTints _monsterTints = new();

    public void Draw(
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
            ? BoatRenderer.Resolve(world.ChunkWorld, ActorMotion.HeldDefinition(world, remote.EquippedWeaponId), remote.Position)
            : default;
        WadingRenderer.Wade wade = hull.IsAboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, remote.Position, hasRig ? rig!.WorldHeight : 35f, r);
        MountRenderer.Breed remoteMount = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f)
            ? MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, ActorMotion.HeldDefinition(world, remote.EquippedWeaponId), remote.VisualEffects, remote.Position)
            : MountRenderer.Breed.None;
        bool remoteRiding = remoteMount != MountRenderer.Breed.None;
        bool suppressWade = jumpHeight > 2f;
        float remoteGait = remoteRiding ? animStates.Gait(remote.NetworkId, remote.Velocity, animTime) : 0f;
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
            GroundMarkerRenderer.DrawRareSlimeAura(batch, footPos, r, animTime);
        }

        if ((vfx & ActorVisualEffectMask.WarHaste) != 0)
        {
            GroundMarkerRenderer.DrawWarHasteFeet(batch, footPos, r, animTime);
        }

        if ((vfx & ActorVisualEffectMask.Slimed) != 0)
        {
            GroundMarkerRenderer.DrawSlimedFeet(batch, footPos, r, animTime);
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
                    WorldActorRenderer.ArmorFxOf(in remote));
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
                    overlays |= RigOverlay.EnrageAura;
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

                // Night empowerment, elite status and boss enrage are painted on the rig (eye-glow, aura, crown, flames), never as lights.
                overlays = (isNight && remote.Kind == EntityKind.Monster ? RigOverlay.NightGlow : RigOverlay.None) |
                           ((rig.IsElite || remote.Rank >= MonsterRank.Elite) ? RigOverlay.EliteCrown : RigOverlay.None) |
                           ((BossEnrage.IsEnraged(remote.Rank, remote.CurrentHealth, remote.MaxHealth) || (vfx & ActorVisualEffectMask.WarHaste) != 0) ? RigOverlay.EnrageAura : RigOverlay.None) |
                           (remote.Kind == EntityKind.Monster ? RigOverlay.HostileEyes : RigOverlay.None) |
                           BossPhaseOverlay(remote.Rank, remote.CurrentHealth, remote.MaxHealth);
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

            float remoteRunLean = 0f;
            if (rig is not null && !norm && clip == WalkClip)
            {
                LocomotionSample stride = animStates.Locomote(remote.NetworkId, rig, remote.Velocity, animTime);
                (clip, eval, remoteRunLean) = (stride.Clip, stride.Time, stride.RunLean);
            }

            if (rig is not null)
            {
                bool remoteDead = remote.Kind == EntityKind.Player && remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
                bool suppressRemoteArms = remoteDead || remoteAction.IsActive || attacking || remote.Attack.IsActive;
                JumpVisualState jumpPose = remoteDead
                    ? default
                    : jumpMotion.Sample(remote.NetworkId, jumpHeight, animTime, footPos, r, wade.IsWading, suppressRemoteArms, jumpDust);

                // Live monsters fade and scale in over MonsterSpawnPose.DurationSeconds after they enter view.
                (float spawnOpacity, float spawnScale) = remote.Kind == EntityKind.Monster
                    ? MonsterSpawnPose.Sample(remote.SpawnAgeSeconds)
                    : (1f, 1f);

                // Monster hurt recoil: knocked back along -facing and squashed; bosses take 40% amplitude.
                Vector2 hurtOffset = Vector2.Zero;
                Vector2? hurtSquash = null;
                float hurtAmplitude = remote.Kind == EntityKind.Monster && remote.Rank == MonsterRank.Boss ? 0.4f : 1f;
                float hurtWeight = remoteDead ? 0f : ActorMotion.HurtLayerWeight(remote.HitFlashRemaining, remote.Attack.IsActive ? hurtAmplitude * MonsterHurtPose.MidSwingAmplitude : hurtAmplitude);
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
                RigPoseLayers remoteSecondary = animStates.StepSecondary(remote.NetworkId, rig, remoteDead ? 0f : ActorMotion.ForwardSpeed(remote.Velocity, facing), animTime);
                ActorMotion.DrawBehindFigure(batch, remote.Position, in remoteAction);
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
                    layers: animStates.Update(remote.NetworkId, rig, clip, eval, norm, animTime) with
                    {
                        RunLean = remoteRunLean,
                        HurtWeight = hurtWeight,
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
                    ActorStatusPainter.Draw(batch, footPos + jumpOffset, r, drawnHeight * spawnScale, vfx, animTime, remote.NetworkId);
                }

                return;
            }
        }

        batch.FillCircle(remote.Position + jumpOffset, r, new ColorRgba(250, 204, 21, 255));
        if ((vfx & (ActorVisualEffectMask.Stunned | ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned | ActorVisualEffectMask.Bleeding)) != 0)
        {
            ActorStatusPainter.Draw(batch, footPos + jumpOffset, r, r * 2f, vfx, animTime, remote.NetworkId);
        }
    }

    // Speed along the screen-horizontal facing: the rigs draw side views mirrored, so the spring lag follows the facing
    // side, and backing off (kiting) swings the cape the other way.
    // Phase 1 and 2 get a tinted aura; phase 3 is the existing enrage aura, so it adds nothing here.
    private static RigOverlay BossPhaseOverlay(MonsterRank rank, float currentHealth, float maxHealth) =>
        BossPhase.Resolve(rank, currentHealth, maxHealth) switch
        {
            1 => RigOverlay.BossPhaseOne,
            2 => RigOverlay.BossPhaseTwo,
            _ => RigOverlay.None,
        };
}
