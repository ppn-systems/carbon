// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public TowerView Tower => _tower.View;

    /// <inheritdoc/>
    public bool TrySendTowerCommand(TowerAction action, ulong npcNetworkId, byte floor) =>
        this.IsReady && _tower.TrySend(action, npcNetworkId, floor);

    private void ShowTowerEnd(TowerEndReason reason)
    {
        string key = reason switch
        {
            TowerEndReason.Completed => "tower.end.completed",
            TowerEndReason.Died => "tower.end.died",
            TowerEndReason.TimedOut => "tower.end.timed_out",
            TowerEndReason.Disconnected => "tower.end.disconnected",
            TowerEndReason.Left or TowerEndReason.None or _ => "tower.end.left",
        };
        lock (_world.Gate)
        {
            _hudNotifications.Add(reason == TowerEndReason.Completed ? HudNotice.Success(GameText.Get(key)) : HudNotice.Info(GameText.Get(key)));
        }
    }

    internal void OnTowerStatus(Contracts.Items.S2C.TowerStatus packet) => _tower.OnStatus(packet);
}
