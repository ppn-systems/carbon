// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Scenes;

public sealed partial class WorldGameplayScene
{
    private RiftAutomation? _riftAutomation;
    private uint _riftPrompt;

    // ADR-106: an offer and a result bring the window up by themselves; a run or walking away from the keeper puts it away.
    private void FollowRift()
    {
        RiftView rift = _session.Rift;
        if (rift.Prompt != _riftPrompt)
        {
            _riftPrompt = rift.Prompt;
            _hudState.OpenRift(0UL);
        }
        else if (_hudState.ShowRiftModal &&
                 (rift.Phase == RiftPhase.Run ||
                  (rift.Phase == RiftPhase.None && !IsWithinNpcReach(_session, _hudState.RiftNpcNetworkId, StationReach.NpcPx + 10f))))
        {
            _hudState.ShowRiftModal = false;
        }
    }
}
