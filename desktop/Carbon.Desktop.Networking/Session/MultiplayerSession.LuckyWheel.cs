// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool IsLuckyWheelSpinPending => _luckyWheel.IsPending;

    /// <inheritdoc/>
    public uint LuckyWheelResultSerial => _luckyWheel.ResultSerial;

    /// <inheritdoc/>
    public LuckyWheelOutcomeView LastLuckyWheelResult
    {
        get
        {
            lock (_world.Gate)
            {
                return _luckyWheel.LastResultLocked;
            }
        }
    }

    /// <inheritdoc/>
    public bool TrySpinLuckyWheel(ulong npcNetworkId, byte spinCount)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            npcNetworkId == 0UL ||
            _luckyWheel.IsPending)
        {
            return false;
        }

        lock (_world.Gate)
        {
            LuckyWheelTable table = _gameData.Items.Rules.LuckyWheel;
            if (!table.IsConfigured || !table.TryGetTicketCost(spinCount, out _))
            {
                return false;
            }
        }

        ushort seq = _inventory.NextSequence();
        return _luckyWheel.TrySendSpin(npcNetworkId, spinCount, seq);
    }
}
