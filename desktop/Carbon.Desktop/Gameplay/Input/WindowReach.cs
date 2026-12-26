// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Puts away a window opened at a station or an NPC once the player walks away, and follows the rift (ADR-106).</summary>
internal sealed class WindowReach(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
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
        if (hud.ForgeWindow.IsOpen && options.ForgePreview is null && options.EnchantPreview is null && !session.IsNearForgeStation(StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.ForgeWindow);
        }

        if (hud.LuckyWheelWindow.IsOpen && !IsWithinNpcReach(session, hud.LuckyWheelWindow.NpcNetworkId, StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.LuckyWheelWindow);
        }

        if (hud.SkillMasterWindow.IsOpen && !IsWithinNpcReach(session, hud.SkillMasterWindow.NpcNetworkId, StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.SkillMasterWindow);
        }

        if (hud.QuestWindow.IsOpen && hud.QuestWindow.NpcNetworkId != 0UL &&
            !IsWithinNpcReach(session, hud.QuestWindow.NpcNetworkId, StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.QuestWindow);
        }

        if (hud.TowerWindow.IsOpen && !IsWithinNpcReach(session, hud.TowerWindow.NpcNetworkId, StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.TowerWindow);
        }

        if (hud.FestivalWindow.IsOpen && !IsWithinNpcReach(session, hud.FestivalWindow.KeeperNetworkId, StationReach.NpcPx + 10f))
        {
            hud.State.Windows.Close(hud.FestivalWindow);
        }

        // ADR-126: the waystone window belongs to the stone it was opened at.
        if (hud.WaystoneWindow.IsOpen &&
            !StationWindowReach.CanStillReach(
                session, hud.WaystoneWindow.Tile.TileX, hud.WaystoneWindow.Tile.TileY, InteractionReach.Of(StructureKind.Waystone)))
        {
            hud.State.Windows.Close(hud.WaystoneWindow);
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
            hud.RiftWindow.Show(0UL);
        }
        else if (hud.RiftWindow.IsOpen &&
                 (rift.Phase == RiftPhase.Run ||
                  (rift.Phase == RiftPhase.None && !IsWithinNpcReach(session, hud.RiftWindow.NpcNetworkId, StationReach.NpcPx + 10f))))
        {
            hud.State.Windows.Close(hud.RiftWindow);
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
