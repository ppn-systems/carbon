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
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders local and remote vector-rigged actors, projectiles, ground loot drops, shadows, wading ripples,
/// slow trails, and action VFX ribbons within the Y-sorted world pass (SRP).
/// </summary>
internal sealed class WorldActorRenderer(IVectorArtStore? art)
{
    private const string DownedClip = "downed";
    private const ulong LocalActorTrackKey = ulong.MaxValue;

    private readonly SlowTrail _slowTrail = new();
    private readonly MonsterEffectTints _monsterTints = new();
    private readonly JumpMotionTracker _jumpMotion = new();
    private readonly JumpDustEffect _jumpDust = new();
    private float _slowTrailTime;

    /// <summary>Advances transient ground jump particles once per render frame.</summary>
    public void BeginFrame(float dt) => _jumpDust.Update(dt);

    /// <summary>Draws active takeoff and landing dust rings and puffs on the ground plane.</summary>
    public void DrawJumpDust(GeometryBatch batch) => _jumpDust.Draw(batch);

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
        float jumpHeight = MathF.Max(0f, world.LocalPlayerJumpHeight);
        ref readonly Collider2D col = ref sim.Entities.GetCollider(entity);
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float tileSize = world.ChunkWorld.TileSize;
        Vector2 footPos = new(entityPos.X, entityPos.Y + col.Radius);
        Vector2 jumpOffset = new(0f, -jumpHeight);
        CompiledVectorRig? rig = null;
        CharacterPalette palette = CharacterPalette.Default;
        bool hasRig = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out rig, out palette);
        WadingRenderer.Wade wade = WadingRenderer.Resolve(world.ChunkWorld, entityPos, hasRig ? rig!.WorldHeight : 35f, col.Radius);
        _slowTrail.Update(footPos, animTime - _slowTrailTime, IsSlowed(world));
        _slowTrailTime = animTime;
        _slowTrail.Draw(batch, col.Radius * 1.1f);

        ActionState action = ShownAction(world.CurrentAction, impact);
        Vector2 facing = action.IsActive
            ? action.AimDirection
            : (world.LocalFacingDirection.LengthSquared() > 1e-4f ? world.LocalFacingDirection : world.LastAttackDirection);
        Direction8 dir8 = DirectionExtensions.FromVector(facing, Direction8.South);
        bool downed = previewDowned || world.LocalDeath is not null;
        bool moving = velocity.LengthSquared() > 9f;
        string clip = downed ? DownedClip : ResolveCharacterClip(action, world.AttackSwingTimer, moving);
        bool isNorm = downed || action.IsActive || world.AttackSwingTimer > 0f;
        RestMode restMode = downed || wade.IsWading ? RestMode.None : world.LocalPlayerRestMode;
        string? restClip = !isNorm && !moving ? RestClip(restMode) : null;
        if (!isNorm && SwimClip(wade.State) is string swimClip)
        {
            clip = swimClip; // ADR-032: strokes on the surface, a breaststroke under it
        }
        else if (restClip is not null)
        {
            clip = restClip;
        }
        else if (!isNorm && jumpHeight > 1.5f)
        {
            // Hold steady idle base while airborne so procedural jump tuck replaces foot walk cycling cleanly.
            clip = "idle";
        }

        bool suppressWade = jumpHeight > 2f;
        if (wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, animTime, 1u);
        }
        else
        {
            DrawActorShadow(batch, in sun, footPos, col.Radius, jumpHeight);
            ColorRgba footRing = restClip is not null
                ? ResolveRestRingColor(restMode, animTime)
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
        Vector2 lean = action.IsActive ? AttackLean(in action) : Vector2.Zero;

        bool suppressArmJump = downed || action.IsActive || world.AttackSwingTimer > 0f || restClip is not null;
        JumpVisualState jumpPose = _jumpMotion.Sample(
            LocalActorTrackKey,
            jumpHeight,
            animTime,
            footPos,
            col.Radius,
            wade.IsWading,
            suppressArmJump,
            _jumpDust);

        if (art is not null && hasRig && rig is not null)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            world.CopyInventorySlots(slots);
            ItemSlot activeItem = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
            uint shownId = restClip is not null
                ? 0U
                : (action.IsActive && action.EquippedItemId != 0U ? action.EquippedItemId : activeItem.ItemId);
            CompiledItemVectorArt? equipped = null;
            if (shownId != 0U)
            {
                _ = art.TryGetItem(shownId, out equipped);
            }

            ushort headId = PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0;
            ushort chestId = PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0;
            ushort legsId = PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0;
            ushort feetId = PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0;
            VisualEquipmentLoadout loadout = new(headId, chestId, legsId, feetId, (ushort)shownId, activeItem.UpgradeLevel);

            VectorRigRenderer.DrawEntityRig(
                batch,
                rig,
                footPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink) + lean,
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
                jumpPose: jumpPose);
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
            DrawRestFeedback(batch, footPos, restMode, animTime);
        }

        if (!suppressWade)
        {
            WadingRenderer.DrawFront(batch, art, tileSize, footPos, in wade, velocity, animTime, 1u);
        }
    }

    public void DrawRemoteEntity(
        GeometryBatch batch,
        IWorldReadModel world,
        in RemoteEntityView remote,
        in SunShadow.State sun,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        Atmosphere atmosphere,
        List<PointLight> lights,
        float animTime)
    {
        if (remote.Kind == EntityKind.Projectile)
        {
            DrawProjectile(batch, in remote, lights);
            return;
        }

        if (remote.Kind == EntityKind.LootDrop)
        {
            DrawLootDrop(batch, art, in remote, animTime);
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

        CompiledVectorRig? wadeRig = null;
        bool hasWadeRig = art is not null && remote.Kind switch
        {
            EntityKind.Player => CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out wadeRig, out _),
            EntityKind.Npc => art.TryGetNpc(remote.ArchetypeId, out wadeRig),
            EntityKind.Monster => art.TryGetMonster(remote.ArchetypeId, out wadeRig),
            EntityKind.Projectile or EntityKind.LootDrop or _ => false,
        };
        uint wadeSeed = (uint)remote.NetworkId;
        WadingRenderer.Wade wade = WadingRenderer.Resolve(world.ChunkWorld, remote.Position, hasWadeRig ? wadeRig!.WorldHeight : 35f, r);
        bool suppressWade = jumpHeight > 2f;
        if (wade.IsWading && !suppressWade)
        {
            WadingRenderer.DrawBehind(batch, footPos, in wade, animTime, wadeSeed);
        }
        else
        {
            DrawActorShadow(batch, in sun, footPos, r, jumpHeight);
        }

        if (remote.Kind == EntityKind.Npc)
        {
            batch.DrawCircle(footPos, r + 2.5f, new ColorRgba(253, 224, 71, 110), 12, 1.1f);
        }
        else if (remote.Kind == EntityKind.Monster)
        {
            if (remote.NetworkId == world.LockedTargetNetworkId)
            {
                float pulse = r + 5.5f + (MathF.Sin(animTime * 8f) * 1.4f);
                batch.DrawCircle(footPos, pulse, new ColorRgba(244, 63, 94, 225), 18, 1.8f);
                batch.DrawCircle(footPos, pulse + 3f, new ColorRgba(250, 204, 21, 160), 18, 1.1f);
            }
        }

        if (art is not null)
        {
            CompiledVectorRig? rig = null;
            CompiledItemVectorArt? remoteWeapon = null;
            CharacterPalette palette = CharacterPalette.Default;
            RigOverlay overlays = RigOverlay.None;
            VisualEquipmentLoadout remoteLoadout = default;
            string clip = moving ? "walk" : "idle";
            ActionState remoteAction = default;
            bool norm = false;
            float eval = animTime + (remote.NetworkId % 7 * 0.13f);

            if (remote.Kind == EntityKind.Player && CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out rig, out palette))
            {
                remoteLoadout = new VisualEquipmentLoadout(
                    remote.EquippedHeadId,
                    remote.EquippedChestId,
                    remote.EquippedLegsId,
                    remote.EquippedFeetId,
                    remote.EquippedWeaponId,
                    remote.WeaponUpgradeLevel);
                if (remote.EquippedWeaponId != 0)
                {
                    _ = art.TryGetItem(remote.EquippedWeaponId, out remoteWeapon);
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
                    clip = HeroAttackPose.ClipName(HeroAttackTiming.StyleOf(remote.ActiveActionKind, remote.ComboStep)) ?? remote.ActiveActionKind switch
                    {
                        ActionAnimationKind.AxeChop => "chop",
                        ActionAnimationKind.PickaxeMine => "mine",
                        ActionAnimationKind.ArcaneWave
                        or ActionAnimationKind.SelfAura
                        or ActionAnimationKind.StaffCast
                        or ActionAnimationKind.BowShot
                        or ActionAnimationKind.VolleyShot
                        or ActionAnimationKind.FlameBurst
                        or ActionAnimationKind.LightningStrike
                        or ActionAnimationKind.GuardAegis => "cast",
                        ActionAnimationKind.None
                        or ActionAnimationKind.SwordSlash
                        or ActionAnimationKind.Punch
                        or ActionAnimationKind.MonsterStrike
                        or ActionAnimationKind.MonsterBowShot
                        or ActionAnimationKind.MonsterSpellCast
                        or ActionAnimationKind.MonsterHeavySlam
                        or ActionAnimationKind.ConsumeItem
                        or ActionAnimationKind.PlaceStructure
                        or ActionAnimationKind.SpinSlash
                        or ActionAnimationKind.EarthSlam
                        or ActionAnimationKind.ShadowDash
                        or _ => "slash",
                    };
                    norm = true;
                    eval = remoteAction.Progress;
                }
                else if (SwimClip(wade.State) is string swimClip)
                {
                    // The terrain is generated on the client, so a remote swimmer's depth needs no extra wire data.
                    clip = swimClip;
                }
                else if (jumpHeight > 1.5f)
                {
                    clip = "idle";
                }
            }
            else if (remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out rig))
            {
                if (jumpHeight > 1.5f)
                {
                    clip = "idle";
                }
            }
            else if (remote.Kind == EntityKind.Monster && art.TryGetMonster(remote.ArchetypeId, out rig))
            {
                if (remote.EquippedHeadId != 0 || remote.EquippedChestId != 0 || remote.EquippedLegsId != 0 || remote.EquippedFeetId != 0 || remote.EquippedWeaponId != 0)
                {
                    remoteLoadout = new VisualEquipmentLoadout(
                        remote.EquippedHeadId,
                        remote.EquippedChestId,
                        remote.EquippedLegsId,
                        remote.EquippedFeetId,
                        remote.EquippedWeaponId,
                        remote.WeaponUpgradeLevel);
                    if (remote.EquippedWeaponId != 0)
                    {
                        _ = art.TryGetItem(remote.EquippedWeaponId, out remoteWeapon);
                    }
                }

                if (!remote.Attack.IsActive && !attacking && jumpHeight > 1.5f)
                {
                    clip = "idle";
                }
                // Night empowerment and elite status are painted on the rig (eye-glow, aura, crown), never as lights.
                overlays = ((world.AuthoritativeIsNight ?? (atmosphere.Night > 0.4f)) ? RigOverlay.NightGlow : RigOverlay.None) |
                           ((rig.IsElite || remote.Rank >= MonsterRank.Elite) ? RigOverlay.EliteCrown : RigOverlay.None);
                if (remote.Attack.IsActive)
                {
                    // Server-authoritative phase timeline (ADR-013): kind-specific clip, beats aligned to phase markers.
                    // ADR-036 D10: the telegraph takes the colour of the effect the monster can apply (green for poison).
                    AttackTelegraphRenderer.Draw(batch, footPos, remote.Attack, animTime, _monsterTints.Resolve(world, remote.ArchetypeId));
                    clip = MonsterAttackAnimator.ResolveClip(rig, remote.ArchetypeId, remote.Attack.AttackKind);
                    AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? attackAnim)
                        ? attackAnim.PhaseMarks
                        : AttackPhaseMarks.Default;
                    eval = MonsterAttackAnimator.ToClipTime(remote.Attack.Phase, remote.Attack.PhaseProgress, in marks);
                    norm = true;
                }
                else if (attacking)
                {
                    clip = remote.ActiveActionKind switch
                    {
                        ActionAnimationKind.MonsterBowShot => "attack_bow",
                        ActionAnimationKind.MonsterSpellCast => "attack_cast",
                        ActionAnimationKind.MonsterHeavySlam => "attack_slam",
                        ActionAnimationKind.None
                        or ActionAnimationKind.Punch
                        or ActionAnimationKind.SwordSlash
                        or ActionAnimationKind.AxeChop
                        or ActionAnimationKind.PickaxeMine
                        or ActionAnimationKind.MonsterStrike
                        or ActionAnimationKind.ConsumeItem
                        or ActionAnimationKind.PlaceStructure
                        or ActionAnimationKind.SpinSlash
                        or ActionAnimationKind.ArcaneWave
                        or ActionAnimationKind.SelfAura
                        or ActionAnimationKind.BowShot
                        or ActionAnimationKind.StaffCast
                        or ActionAnimationKind.EarthSlam
                        or ActionAnimationKind.ShadowDash
                        or ActionAnimationKind.VolleyShot
                        or ActionAnimationKind.FlameBurst
                        or ActionAnimationKind.LightningStrike
                        or ActionAnimationKind.GuardAegis
                        or _ => "attack",
                    };
                    norm = true;
                    eval = 1f - Math.Clamp(remote.AttackAnimRemaining / MathF.Max(0.05f, remote.AttackAnimDuration), 0f, 1f);
                }
            }

            float heightOverride = 0f;
            if (remote.Kind == EntityKind.Monster && rig is not null)
            {
                float rankScale = remote.Rank switch
                {
                    MonsterRank.Veteran => 1.05f,
                    MonsterRank.Elite => 1.11f,
                    MonsterRank.Champion => 1.17f,
                    MonsterRank.Mythic => 1.24f,
                    MonsterRank.Normal or MonsterRank.Boss or _ => 1.0f,
                };
                if (rankScale > 1.0f)
                {
                    heightOverride = rig.WorldHeight * rankScale;
                }
            }

            if (rig is not null)
            {
                bool remoteDead = remote.Kind == EntityKind.Player && remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
                bool suppressRemoteArms = remoteDead || remoteAction.IsActive || attacking || remote.Attack.IsActive;
                JumpVisualState jumpPose = remoteDead
                    ? default
                    : _jumpMotion.Sample(remote.NetworkId, jumpHeight, animTime, footPos, r, wade.IsWading, suppressRemoteArms, _jumpDust);

                VectorRigRenderer.DrawEntityRig(
                    batch,
                    rig,
                    footPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink) + (remoteAction.IsActive ? AttackLean(in remoteAction) : Vector2.Zero),
                    dir8,
                    clip,
                    eval,
                    norm,
                    heightOverride,
                    flash,
                    equippedItem: remoteWeapon,
                    action: remoteAction,
                    swingTimer: remoteAction.IsActive ? 0f : remote.AttackAnimRemaining,
                    palette: palette,
                    equipment: remoteLoadout,
                    art: art,
                    overlays: overlays,
                    overlayTime: animTime + (remote.NetworkId % 11 * 0.37f),
                    jumpPose: jumpPose);
                if (remoteAction.IsActive)
                {
                    WeaponTrailRenderer.Draw(batch, rig, remoteWeapon, footPos + jumpOffset + new Vector2(0f, suppressWade ? 0f : wade.Sink), dir8, in remoteAction, remote.WeaponUpgradeLevel);
                }

                if (!suppressWade)
                {
                    WadingRenderer.DrawFront(batch, art, world.ChunkWorld.TileSize, footPos, in wade, remote.Velocity, animTime, wadeSeed);
                }

                return;
            }
        }

        batch.FillCircle(remote.Position + jumpOffset, r, new ColorRgba(250, 204, 21, 255));
    }

    public static void DrawActionTrails(GeometryBatch batch, IWorldTerrainView terrain, IWorldCombatView combat, Vector2 playerPos)
    {
        ActionState activeAction = combat.CurrentAction;
        if (activeAction.IsActive)
        {
            if (ReleaseVfxProgress(activeAction.Kind, activeAction.ComboStep, activeAction.Progress) is float localVfx)
            {
                ActionVfxRenderer.DrawActionTrail(
                    batch,
                    playerPos,
                    activeAction.Kind,
                    activeAction.AimDirection,
                    localVfx,
                    activeAction.ComboStep,
                    activeAction.EquippedItemId);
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
                if (ReleaseVfxProgress(remoteKind, r.ComboStep, rProg) is float remoteVfx)
                {
                    ActionVfxRenderer.DrawActionTrail(
                        batch,
                        r.Position,
                        remoteKind,
                        r.FacingDirection,
                        remoteVfx,
                        r.ComboStep,
                        r.EquippedWeaponId);
                }
            }
        }
    }

    public static string? SwimClip(SwimState state) => state switch
    {
        SwimState.Swimming => "swim",
        SwimState.Diving => "dive",
        SwimState.Walking or SwimState.Wading => null,
        _ => null,
    };

    public static string? RestClip(RestMode mode) => mode switch
    {
        RestMode.Sitting => "sit",
        RestMode.Sleeping or RestMode.SleepingComfortable => "sleep",
        RestMode.None or _ => null,
    };

    public static string ResolveCharacterClip(ActionState action, float attackSwingTimer, bool moving)
    {
        if (action.IsActive && HeroAttackPose.ClipName(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep)) is string attackClip)
        {
            return attackClip;
        }

        if (action.IsActive)
        {
            return action.Kind switch
            {
                ActionAnimationKind.AxeChop => "chop",
                ActionAnimationKind.PickaxeMine => "mine",
                ActionAnimationKind.SwordSlash
                or ActionAnimationKind.MonsterStrike
                or ActionAnimationKind.MonsterBowShot
                or ActionAnimationKind.MonsterSpellCast
                or ActionAnimationKind.MonsterHeavySlam
                or ActionAnimationKind.SpinSlash
                or ActionAnimationKind.EarthSlam
                or ActionAnimationKind.ShadowDash => "slash",
                ActionAnimationKind.ArcaneWave
                or ActionAnimationKind.SelfAura
                or ActionAnimationKind.StaffCast
                or ActionAnimationKind.BowShot
                or ActionAnimationKind.VolleyShot
                or ActionAnimationKind.FlameBurst
                or ActionAnimationKind.LightningStrike
                or ActionAnimationKind.GuardAegis => "cast",
                ActionAnimationKind.PlaceStructure => "chop",
                ActionAnimationKind.ConsumeItem => "idle",
                ActionAnimationKind.Punch or ActionAnimationKind.None or _ => moving ? "walk" : "idle",
            };
        }

        return attackSwingTimer > 0f ? "slash" : (moving ? "walk" : "idle");
    }

    public static float? ReleaseVfxProgress(ActionAnimationKind kind, byte comboStep, float progress)
    {
        HeroAttackStyle style = HeroAttackTiming.StyleOf(kind, comboStep);
        if (style == HeroAttackStyle.None)
        {
            return progress;
        }

        if (style is not (HeroAttackStyle.BowShot or HeroAttackStyle.StaffCast))
        {
            return null;
        }

        float contact = HeroAttackTiming.For(style).ContactFraction;
        return progress < contact ? null : (progress - contact) / MathF.Max(1e-4f, 1f - contact);
    }

    public static ActionState ShownAction(ActionState action, ImpactPresenter impact)
    {
        ArgumentNullException.ThrowIfNull(impact);
        if (!action.IsActive)
        {
            return action;
        }

        float shown = MathF.Min(impact.DisplayedProgress(in action), 0.9999f);
        return action with { RemainingSeconds = action.DurationSeconds * (1f - shown) };
    }

    public static Vector2 AttackLean(in ActionState action)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(action.Kind, action.ComboStep));
        Vector2 aim = action.AimDirection;
        return timing.Total > 0f && aim.LengthSquared() > 1e-4f
            ? Vector2.Normalize(aim) * timing.LeanAt(action.Progress)
            : Vector2.Zero;
    }

    /// <summary>
    /// An actor's shadow: a soft contact shadow right under the feet (always, so actors stay grounded at night), plus a
    /// short sun shadow cast by its body.
    /// </summary>
    private static void DrawActorShadow(GeometryBatch batch, in SunShadow.State sun, Vector2 footPos, float radius, float jumpHeight = 0f)
    {
        float heightRatio = Math.Clamp(jumpHeight / 26f, 0f, 1.25f);
        float smoothRatio = MathF.Sqrt(Math.Clamp(heightRatio, 0f, 1f));
        float scale = 1f - (0.38f * smoothRatio);
        byte contactAlpha = (byte)MathF.Round(108f * (1f - (0.50f * smoothRatio)));
        SunShadow.Draw(batch, in sun, footPos, radius * 0.82f * scale, 26f, 54f * (1f - (0.30f * smoothRatio)));
        batch.FillRadialGradient(new Vector2(footPos.X, footPos.Y + 1f), radius * 1.32f * scale, new ColorRgba(0, 0, 0, contactAlpha), new ColorRgba(0, 0, 0, 0), 12, 0.55f);
    }

    /// <summary>Gets whether the local player has an effect that lowers move speed (ADR-029).</summary>
    private static bool IsSlowed(IWorldCombatView world)
    {
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (world.StatusEffectDefinitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def) && def.MoveSpeedMultiplier < 1f)
            {
                return true;
            }
        }

        return false;
    }

    private static void DrawLootDrop(GeometryBatch batch, IVectorArtStore? art, in RemoteEntityView remote, float animTime)
    {
        float bob = (MathF.Sin((animTime * 4.2f) + remote.NetworkId) * 2.8f) - 5f;
        byte alpha = remote.IsLootLocked ? (byte)105 : (byte)255;
        batch.FillCircle(new Vector2(remote.Position.X + 1f, remote.Position.Y + 4f), 8.5f, new ColorRgba(0, 0, 0, remote.IsLootLocked ? (byte)50 : (byte)95), 10);

        CompiledItemVectorArt? lootArt = null;
        bool hasArt = art is not null && remote.LootCurrency switch
        {
            LootCurrency.Gold => art.TryGetUiIcon("coin", out lootArt),
            LootCurrency.Diamond => art.TryGetUiIcon("diamond", out lootArt),
            LootCurrency.None or _ => art.TryGetItem(remote.ArchetypeId, out lootArt),
        };
        if (!hasArt || lootArt is null)
        {
            batch.FillCircle(new Vector2(remote.Position.X, remote.Position.Y + bob), 6f, new ColorRgba(250, 204, 21, (byte)(240 * alpha / 255)), 10);
            return;
        }

        if (!remote.IsLootLocked)
        {
            ColorRgba beamCol = remote.WeaponUpgradeLevel > 0
                ? new ColorRgba(34, 211, 238, 70)
                : new ColorRgba(lootArt.AccentColor.R, lootArt.AccentColor.G, lootArt.AccentColor.B, 55);
            batch.FillRectangle(new RectangleF(remote.Position.X - 3f, remote.Position.Y - 22f, 6f, 24f), beamCol);
        }

        ColorRgba ringCol = remote.IsLootLocked
            ? new ColorRgba(148, 163, 184, 90)
            : remote.WeaponUpgradeLevel > 0
                ? new ColorRgba(34, 211, 238, 170)
                : new ColorRgba(lootArt.AccentColor.R, lootArt.AccentColor.G, lootArt.AccentColor.B, 140);
        batch.DrawCircle(new Vector2(remote.Position.X, remote.Position.Y + 2f), 10.5f, ringCol, 14, 1.2f);
        float size = remote.LootCurrency == LootCurrency.None ? 18f : 14f;
        VectorRigRenderer.DrawItemIcon(batch, lootArt, new Vector2(remote.Position.X, remote.Position.Y + bob), size, alpha: alpha);
    }

    private static void DrawProjectile(GeometryBatch batch, in RemoteEntityView proj, List<PointLight> lights)
    {
        Vector2 vel = proj.Velocity.LengthSquared() > 1e-4f
            ? Vector2.Normalize(proj.Velocity)
            : Vector2.UnitX;
        Vector2 perp = new(-vel.Y, vel.X);
        Vector2 pos = proj.Position + new Vector2(0f, -8f);

        switch (proj.ArchetypeId)
        {
            case 2: // ArcaneBolt (blue/cyan energy orb + trail)
                batch.DrawLine(pos - (vel * 12f), pos, new ColorRgba(56, 189, 248, 175), 3.4f);
                batch.FillCircle(pos, 5.2f, new ColorRgba(56, 189, 248, 225), 10);
                batch.FillCircle(pos, 2.8f, new ColorRgba(224, 242, 254, 255), 8);
                lights.Add(new PointLight(pos, 48f, new ColorRgba(56, 189, 248), 0.55f));
                break;

            case 4: // DarkBolt (Ash Wraith violet flame bolt)
                batch.DrawLine(pos - (vel * 11f), pos, new ColorRgba(168, 85, 247, 185), 3.2f);
                batch.FillCircle(pos, 5.0f, new ColorRgba(147, 51, 234, 230), 10);
                batch.FillCircle(pos, 2.4f, new ColorRgba(245, 208, 254, 255), 8);
                lights.Add(new PointLight(pos, 42f, new ColorRgba(192, 132, 252), 0.45f));
                break;

            case 6: // Shaman Hex Bolt (bright violet/magenta hex orb)
                batch.DrawLine(pos - (vel * 13f), pos, new ColorRgba(217, 70, 239, 195), 3.6f);
                batch.FillCircle(pos, 5.8f, new ColorRgba(168, 85, 247, 235), 12);
                batch.FillCircle(pos, 2.8f, new ColorRgba(250, 232, 255, 255), 8);
                lights.Add(new PointLight(pos, 52f, new ColorRgba(217, 70, 239), 0.55f));
                break;

            case 3: // CrystalArrow (glowing prism arrow)
                batch.DrawLine(pos - (vel * 11f), pos + (vel * 6f), new ColorRgba(34, 211, 238, 235), 2.2f);
                batch.FillTriangle(pos + (vel * 9f), pos + (vel * 2f) + (perp * 3.0f), pos + (vel * 2f) - (perp * 3.0f), new ColorRgba(224, 242, 254, 255));
                lights.Add(new PointLight(pos, 36f, new ColorRgba(34, 211, 238), 0.35f));
                break;

            case 5: // BoneArrow (Skeleton Archer crimson-tipped arrow)
                batch.DrawLine(pos - (vel * 10f), pos + (vel * 5f), new ColorRgba(226, 232, 240, 230), 1.8f);
                batch.FillTriangle(pos + (vel * 8.5f), pos + (vel * 2f) + (perp * 2.6f), pos + (vel * 2f) - (perp * 2.6f), new ColorRgba(244, 63, 94, 255));
                break;

            default: // 1: Hunting Arrow
                batch.DrawLine(pos - (vel * 10f), pos + (vel * 5f), new ColorRgba(217, 119, 6, 240), 1.9f);
                batch.FillTriangle(pos + (vel * 8.5f), pos + (vel * 2f) + (perp * 2.8f), pos + (vel * 2f) - (perp * 2.8f), new ColorRgba(248, 250, 252, 255));
                break;
        }
    }

    private static ColorRgba ResolveRestRingColor(RestMode mode, float animTime)
    {
        float pulse = 0.5f + (0.5f * MathF.Sin(animTime * 2.6f));
        byte alpha = (byte)(125f + (pulse * 70f));
        return mode == RestMode.SleepingComfortable
            ? new ColorRgba(238, 212, 148, alpha)
            : new ColorRgba(148, 140, 232, alpha);
    }

    private static void DrawRestFeedback(GeometryBatch batch, Vector2 footPos, RestMode mode, float animTime)
    {
        bool sleeping = mode is RestMode.Sleeping or RestMode.SleepingComfortable;
        if (sleeping)
        {
            ColorRgba baseCol = mode == RestMode.SleepingComfortable
                ? new ColorRgba(253, 230, 138, 255)
                : new ColorRgba(199, 210, 254, 255);
            const int count = 3;
            for (int i = 0; i < count; i++)
            {
                float phase = ((animTime * 0.45f) + (i / (float)count)) % 1f;
                float fade = MathF.Sin(phase * MathF.PI);
                byte alpha = (byte)Math.Clamp((int)(fade * 225f), 0, 255);
                if (alpha == 0)
                {
                    continue;
                }

                float swayX = MathF.Sin((phase * MathF.Tau) + (i * 1.4f)) * 2.6f;
                Vector2 center = footPos + new Vector2(8f + (phase * 7f) + swayX, -14f - (phase * 18f));
                float size = 2.6f + (phase * 2.2f);
                DrawZGlyph(batch, center, size, new ColorRgba(baseCol.R, baseCol.G, baseCol.B, alpha), 1.35f);
            }

            return;
        }

        // Sitting rest: calm rising ambient recovery motes + subtle floating 'z'.
        ColorRgba moteCol = new(167, 139, 250, 255);
        for (int i = 0; i < 2; i++)
        {
            float phase = ((animTime * 0.55f) + (i * 0.5f)) % 1f;
            float fade = MathF.Sin(phase * MathF.PI);
            byte alpha = (byte)Math.Clamp((int)(fade * 210f), 0, 255);
            if (alpha == 0)
            {
                continue;
            }

            float side = i == 0 ? -7f : 7f;
            float sway = MathF.Sin((phase * MathF.Tau) + i) * 2.0f;
            Vector2 pos = footPos + new Vector2(side + sway, -12f - (phase * 16f));
            batch.FillCircle(pos, 1.4f + (phase * 0.9f), new ColorRgba(moteCol.R, moteCol.G, moteCol.B, alpha), 8);
        }

        float zPhase = animTime * 0.48f % 1f;
        byte zAlpha = (byte)Math.Clamp((int)(MathF.Sin(zPhase * MathF.PI) * 190f), 0, 255);
        if (zAlpha > 0)
        {
            Vector2 zCenter = footPos + new Vector2(7f + (MathF.Sin(zPhase * MathF.Tau) * 1.8f), -22f - (zPhase * 11f));
            DrawZGlyph(batch, zCenter, 2.2f + (zPhase * 1.1f), new ColorRgba(196, 181, 253, zAlpha), 1.2f);
        }
    }

    private static void DrawZGlyph(GeometryBatch batch, Vector2 center, float halfSize, ColorRgba color, float thickness)
    {
        Vector2 topLeft = new(center.X - halfSize, center.Y - halfSize);
        Vector2 topRight = new(center.X + halfSize, center.Y - halfSize);
        Vector2 botLeft = new(center.X - halfSize, center.Y + halfSize);
        Vector2 botRight = new(center.X + halfSize, center.Y + halfSize);
        batch.DrawLine(topLeft, topRight, color, thickness);
        batch.DrawLine(topRight, botLeft, color, thickness);
        batch.DrawLine(botLeft, botRight, color, thickness);
    }
}
