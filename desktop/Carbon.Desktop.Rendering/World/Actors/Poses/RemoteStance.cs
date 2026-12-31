// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// What a replicated figure's rig is in this frame, before an act or an arrival changes it: its clip and the place in
/// it, what it wears and holds, and the lasting looks painted on it. One choice for each kind of body.
/// </summary>
/// <param name="Clip">The clip.</param>
/// <param name="Time">Seconds into the clip, or its share when <paramref name="IsNormalized"/>.</param>
/// <param name="IsNormalized">Whether <paramref name="Time"/> is a share of the clip.</param>
internal readonly record struct RemoteStance(string Clip, float Time, bool IsNormalized)
{
    private const string DownedClip = "downed";

    // Higher off the ground than this a figure does not walk.
    private const float AirborneHeight = 1.5f;

    /// <summary>The armour worn and the weapon shown.</summary>
    public VisualEquipmentLoadout Loadout { get; init; }

    /// <summary>The art of the thing in hand.</summary>
    public CompiledItemVectorArt? Weapon { get; init; }

    /// <summary>The lasting looks painted on the rig.</summary>
    public RigOverlay Overlays { get; init; }

    /// <summary>The swing, skill or act that runs; only a player's is drawn so.</summary>
    public ActionState Action { get; init; }

    /// <summary>The sideways shake of a monster that winds up.</summary>
    public float Tremble { get; init; }

    /// <summary>The stance of another player.</summary>
    public static RemoteStance OfPlayer(
        IVectorArtLibrary art,
        CompiledVectorRig rig,
        in RemoteEntityView remote,
        in ActorFooting footing,
        in MountScene mounted,
        in BoatScene boat,
        bool posedByCast,
        bool moving,
        ImpactFeelOptions feel,
        float animTime)
    {
        bool seated = footing.Aboard || footing.IsRiding;
        // The warm water of a hot spring hides what is held, as a seat does.
        bool handsHidden = seated || footing.Wade.InSpring;
        CompiledItemVectorArt? weapon = null;
        VisualEquipmentLoadout loadout = new(
            remote.EquippedHeadId,
            remote.EquippedChestId,
            remote.EquippedLegsId,
            remote.EquippedFeetId,
            handsHidden ? (ushort)0 : remote.EquippedWeaponId,
            remote.WeaponUpgradeLevel,
            remote.WeaponEnchantLines,
            WorldActorRenderer.ArmorFxOf(in remote));
        if (remote.EquippedWeaponId != 0 && !handsHidden)
        {
            _ = art.TryGetItem(remote.EquippedWeaponId, out weapon);
        }

        string clip = moving && !seated ? Stride.WalkClip : ActorClipResolver.IdleClip;
        float time = IdleTime(in remote, animTime);
        bool normalized = false;
        ActionState action = default;
        SwimState swim = footing.Wade.State;
        if (RemoteActorPresenter.IsDead(in remote))
        {
            (clip, time, normalized) = (DownedClip, 1f, true);
        }
        else if (remote.AttackAnimRemaining > 0f && !posedByCast
            && ActPicture.IsShown(remote.ActiveActionKind, moving, seated || swim != SwimState.Walking))
        {
            action = new ActionState(
                remote.ActiveActionKind,
                MathF.Max(0.05f, remote.AttackAnimDuration),
                remote.AttackAnimRemaining,
                ActorClipResolver.Facing(in remote),
                ActPicture.IsAct(remote.ActiveActionKind) ? remote.ActItemId : remote.EquippedWeaponId,
                remote.ComboStep);
            clip = ActorClipResolver.ResolveRemotePlayerAttackClip(rig, remote.ActiveActionKind, remote.ComboStep);
            (time, normalized) = (action.Progress, true);
        }
        else if (ActorClipResolver.SwimClip(swim) is string swimClip)
        {
            // The terrain is generated on the client, so a remote swimmer's depth needs no extra wire data.
            clip = swimClip;
        }
        else if (footing.Jump > AirborneHeight)
        {
            clip = ActorClipResolver.IdleClip;
        }

        if (!normalized && mounted.RiderClip is { } riderClip)
        {
            clip = riderClip;
        }

        if (!normalized && boat.SailorClip is { } sailorClip)
        {
            clip = sailorClip;
            normalized = boat.SailorFollowsStroke;
            time = normalized ? boat.Stroke : time;
        }

        ActorVisualEffectMask vfx = remote.VisualEffects;
        if ((vfx & ActorVisualEffectMask.Preparing) != 0 && !normalized && !seated && JourneyPose.Fits(rig))
        {
            (clip, time, normalized) = (JourneyPose.Clip, JourneyPose.At(animTime, feel.ReduceMotion), true);
        }

        if (!normalized && ActorClipResolver.RestClip(footing.Rest) is { } restClip)
        {
            // A resting figure holds nothing.
            (clip, weapon) = (restClip, null);
            loadout = loadout with { WeaponId = 0 };
        }

        return new RemoteStance(clip, time, normalized)
        {
            Loadout = loadout,
            Weapon = weapon,
            Overlays = (vfx & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage | WorldActorRenderer.StillOverlay(feel) : RigOverlay.None,
            Action = action,
        };
    }

    /// <summary>The stance of a villager.</summary>
    public static RemoteStance OfVillager(in RemoteEntityView remote, bool moving, float jumpHeight, bool isNight, float animTime) =>
        new(moving && !(jumpHeight > AirborneHeight) ? Stride.WalkClip : ActorClipResolver.IdleClip, IdleTime(in remote, animTime), false)
        {
            Overlays = isNight ? RigOverlay.AfterDark : RigOverlay.None,
        };

    /// <summary>The stance of a monster or a pet.</summary>
    public static RemoteStance OfBeast(
        IVectorArtLibrary art,
        CompiledVectorRig rig,
        in RemoteEntityView remote,
        Direction8 direction,
        float jumpHeight,
        bool isNight,
        ImpactFeelOptions feel,
        float animTime)
    {
        CompiledItemVectorArt? weapon = null;
        VisualEquipmentLoadout loadout = default;
        if (remote.EquippedHeadId != 0 || remote.EquippedChestId != 0 || remote.EquippedLegsId != 0 || remote.EquippedFeetId != 0
            || remote.EquippedWeaponId != 0)
        {
            loadout = new VisualEquipmentLoadout(
                remote.EquippedHeadId,
                remote.EquippedChestId,
                remote.EquippedLegsId,
                remote.EquippedFeetId,
                remote.EquippedWeaponId,
                remote.WeaponUpgradeLevel,
                remote.WeaponEnchantLines);
            if (remote.EquippedWeaponId != 0)
            {
                _ = art.TryGetItem(remote.EquippedWeaponId, out weapon);
            }
        }

        (string clip, float time, bool normalized) =
            PetPose.Over(MonsterClip.Of(in remote, rig, animTime, jumpHeight), remote.Posture, rig, direction, feel.ReduceMotion);

        // Night, rank, boss phase and rage are painted on the rig (eyes, outline, head mark, palette, flames), never as lights.
        RigOverlay overlays = (isNight && remote.Kind == EntityKind.Monster ? RigOverlay.NightGlow : RigOverlay.None) |
            RigRankLook.Lasting(remote.Rank, rig.IsElite, remote.CurrentHealth, remote.MaxHealth, fallen: false) |
            ((remote.VisualEffects & ActorVisualEffectMask.WarHaste) != 0 ? RigOverlay.Rage : RigOverlay.None) |
            (remote.Kind == EntityKind.Monster ? RigOverlay.HostileEyes : RigOverlay.None) |
            WorldActorRenderer.StillOverlay(feel);
        return new RemoteStance(clip, time, normalized)
        {
            Loadout = loadout,
            Weapon = weapon,
            Overlays = overlays,
            Tremble = remote.Attack.IsActive ? MonsterAttackAnimator.WindupTrembleOffset(rig.WindupTremble, remote.Attack, animTime) : 0f,
        };
    }

    // Each figure breathes a little apart from the others.
    private static float IdleTime(in RemoteEntityView remote, float animTime) => animTime + (remote.NetworkId % 7 * 0.13f);
}
