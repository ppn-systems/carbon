// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using FluentAssertions;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A reset of the attributes is asked for only where there is something to reset and something that pays it.</summary>
public sealed class AttributeRespecTests : IDisposable
{
    private const uint ElixirId = 370;

    private readonly TcpListener _silent = new(IPAddress.Loopback, 0);
    private readonly ReplicatedWorld _world = new();
    private readonly LocalPlayerState _local;
    private readonly InventoryBag _bag;
    private readonly SessionFeedback _feedback;
    private readonly Recording _sent = new();

    public AttributeRespecTests()
    {
        _local = new LocalPlayerState(_world.Gate);
        _bag = new InventoryBag(_world);
        _feedback = new SessionFeedback(_world.Gate);
        _silent.Start();
    }

    public void Dispose() => _silent.Dispose();

    [Fact]
    public async Task TryRespecAttributes_NothingSpent_SaysSoAndAsksNothing()
    {
        using TcpSession tcp = await this.ConnectAsync();
        this.Carry(ElixirId);

        bool asked = this.Growth(tcp).TryRespecAttributes();

        asked.Should().BeFalse();
        _feedback.Notices.Should().Equal(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
        _sent.Packets.Should().BeEmpty();
    }

    [Fact]
    public async Task TryRespecAttributes_NoElixir_SaysSoAndAsksNothing()
    {
        using TcpSession tcp = await this.ConnectAsync();
        _local.Growth.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 10);

        bool asked = this.Growth(tcp).TryRespecAttributes();

        asked.Should().BeFalse();
        _feedback.Notices.Should().Equal(HudNotice.Warning(GameText.Get("character.respec_need_elixir")));
        _sent.Packets.Should().BeEmpty();
    }

    [Fact]
    public async Task TryRespecAttributes_ElixirCarried_AsksOnce()
    {
        using TcpSession tcp = await this.ConnectAsync();
        _local.Growth.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 10);
        this.Carry(ElixirId);

        bool asked = this.Growth(tcp).TryRespecAttributes();

        asked.Should().BeTrue();
        _feedback.Notices.Should().Equal(HudNotice.Info(GameText.Format("character.respec_sent", new TextArg("tn", 0UL))));
        _sent.Packets.Should().Equal(typeof(ResetAttributes));
    }

    [Fact]
    public void TryRespecAttributes_LinkDown_SaysNothing()
    {
        _local.Growth.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 10);
        this.Carry(ElixirId);

        bool asked = this.Growth(tcp: null).TryRespecAttributes();

        asked.Should().BeFalse();
        _feedback.Notices.Should().BeEmpty();
        _sent.Packets.Should().BeEmpty();
    }

    private GrowthSession Growth(TcpSession? tcp)
    {
        GameplayCommandSender commands = new(_sent);
        AttributeRespec respec = new(_world, _local, new SyncedProgressionConfig(), _bag, new SyncedItemCatalog(), commands, _feedback);
        return new GrowthSession(_world, _local, respec, tcp is null ? Outbox.Offline : Outbox.Over(tcp), commands, _feedback);
    }

    private void Carry(uint itemId) => _bag.Container.SetSlot(0, new ItemSlot(itemId, 1));

    private async Task<TcpSession> ConnectAsync()
    {
        ushort port = (ushort)((IPEndPoint)_silent.LocalEndpoint).Port;
        TcpSession tcp = new(new TransportOptions { Address = "127.0.0.1", Port = port }, null);
        await tcp.ConnectAsync("127.0.0.1", port, CancellationToken.None).ConfigureAwait(true);
        return tcp;
    }

    private sealed class Recording : IGameplayPacketTransport
    {
        public List<Type> Packets { get; } = [];

        public ValueTask SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            this.Packets.Add(typeof(TPacket));
            return ValueTask.CompletedTask;
        }

        public ValueTask SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
            TPacket packet, DeliveryMethod deliveryMethod, byte channel)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            this.Packets.Add(typeof(TPacket));
            return ValueTask.CompletedTask;
        }
    }
}
