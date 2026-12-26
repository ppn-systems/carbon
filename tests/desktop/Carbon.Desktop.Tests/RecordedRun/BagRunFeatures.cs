// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>Who takes each packet of the bag's recorded run: the one place of it that knows the session's classes.</summary>
internal sealed class BagRunFeatures(MultiplayerSession session)
{
    public void Take(InventorySlotChanged packet) => session.Feature<InventorySession>().OnSlotChanged(packet);

    public void Take(ItemDurabilityAlert packet) => session.Feature<InventorySession>().OnDurabilityAlert(packet);

    /// <summary>Starts reading the server's whole bag.</summary>
    public Task FetchAsync(TcpSession tcp, CancellationToken ct) =>
        this.Part<InventoryFilling>("_filling").FetchAsync(tcp, RequestOptions.Default.WithTimeout(10_000), ct);

    public void LoseTheConnection() =>
        _ = typeof(MultiplayerSession).GetMethod("OnConnectionLost", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(session, null);

    private T Part<T>(string field) =>
        (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
}
