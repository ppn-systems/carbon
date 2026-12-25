// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Puts away a window opened at a station or an NPC once the player walks away, and follows the rift (ADR-106).</summary>
internal sealed class WindowReach(IWorldSession session, HudUiState hudState, DesktopOptions options)
{
    // What the session counted before the world was shown is old news; only a later prompt opens the window.
    private uint _riftPrompt = session.Rift.View.Prompt;

    public void Update()
    {
        // A capture opens a window away from its station or character (CARBON_CAPTURE_MODAL), so nothing puts it away.
        if (options.CaptureModal.Length > 0)
        {
            this.FollowRift();
            return;
        }

        // Close with 10 px hysteresis beyond StationReach.NpcPx so standing right on the 175 px boundary doesn't flicker.
        if (hudState.ShowForgeModal && options.ForgePreview is null && options.EnchantPreview is null && !session.IsNearForgeStation(StationReach.NpcPx + 10f))
        {
            hudState.ShowForgeModal = false;
        }

        if (hudState.ShowLuckyWheelModal && !IsWithinNpcReach(session, hudState.LuckyWheelNpcNetworkId, StationReach.NpcPx + 10f))
        {
            hudState.ShowLuckyWheelModal = false;
        }

        if (hudState.ShowSkillMasterModal && !IsWithinNpcReach(session, hudState.SkillMasterNpcNetworkId, StationReach.NpcPx + 10f))
        {
            hudState.ShowSkillMasterModal = false;
        }

        if (hudState.ShowQuestModal && hudState.QuestNpcNetworkId != 0UL &&
            !IsWithinNpcReach(session, hudState.QuestNpcNetworkId, StationReach.NpcPx + 10f))
        {
            hudState.ShowQuestModal = false;
        }

        if (hudState.ShowTowerModal && !IsWithinNpcReach(session, hudState.TowerNpcNetworkId, StationReach.NpcPx + 10f))
        {
            hudState.ShowTowerModal = false;
        }

        if (hudState.ShowFestivalModal && !IsWithinNpcReach(session, hudState.FestivalKeeperNetworkId, StationReach.NpcPx + 10f))
        {
            hudState.ShowFestivalModal = false;
        }

        // ADR-126: the waystone window belongs to the stone it was opened at.
        if (hudState.ShowWaystoneModal &&
            !Interaction.StationWindowReach.CanStillReach(
                session, hudState.WaystoneTile.TileX, hudState.WaystoneTile.TileY, InteractionReach.Of(StructureKind.Waystone)))
        {
            hudState.ShowWaystoneModal = false;
        }

        this.FollowRift();
    }

    // ADR-106: an offer and a result bring the window up by themselves; a run or walking away from the keeper puts it away.
    private void FollowRift()
    {
        RiftView rift = session.Rift.View;
        if (rift.Prompt != _riftPrompt)
        {
            _riftPrompt = rift.Prompt;
            hudState.OpenRift(0UL);
        }
        else if (hudState.ShowRiftModal &&
                 (rift.Phase == RiftPhase.Run ||
                  (rift.Phase == RiftPhase.None && !IsWithinNpcReach(session, hudState.RiftNpcNetworkId, StationReach.NpcPx + 10f))))
        {
            hudState.ShowRiftModal = false;
        }
    }

    private static bool IsWithinNpcReach(IWorldSession session, ulong npcNetworkId, float maxDistance)
    {
        if (npcNetworkId == 0UL)
        {
            return false;
        }

        Vector2 playerPos = session.LocalPlayerInterpolatedPosition;
        float maxDistSq = maxDistance * maxDistance;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == npcNetworkId && remote.Kind == EntityKind.Npc)
            {
                return Vector2.DistanceSquared(playerPos, remote.Position) <= maxDistSq;
            }
        }

        return false;
    }
}
