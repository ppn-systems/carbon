// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Identity.Profiles.C2S;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Contracts.Maps.Travel.C2S;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-191 D6 over a real dispatcher: a request out of its bounds is answered with a FAIL directive that names a
/// malformed packet, in every module that takes a text or a list, and the client says so without waiting.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class RefusedBoundsTests
{
    // The requests under test wait 4 to 5 s for a reply, so an answer within this proves the wait was cut short.
    private static readonly TimeSpan s_atOnce = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task AHostileRequest_IsAnsweredAsMalformed_InEveryModule()
    {
        RefusingHost host = await RefusingHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = Transport();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", host.TcpPort, static () => { }, CancellationToken.None).ConfigureAwait(true);

        // Config: one name too long, and more paths than a request takes.
        await IsMalformedAsync<FetchConfigDocuments>(tcp, p => p.Names = [new string('a', FetchConfigDocuments.MaxNamesItemLength + 1)]).ConfigureAwait(true);
        await IsMalformedAsync<FetchModAssets>(tcp, p => p.Paths = [.. Enumerable.Repeat("a", FetchModAssets.MaxPaths + 1)]).ConfigureAwait(true);

        // Identity: no name at all, and a password above its bound.
        await IsMalformedAsync<SignIn>(tcp, p => (p.Username, p.Password) = (null!, "password123")).ConfigureAwait(true);
        await IsMalformedAsync<SignIn>(tcp, p => (p.Username, p.Password) = ("someone", new string('a', SignIn.MaxPassword + 1))).ConfigureAwait(true);

        // Maps: fewer characters than the bound, more bytes than it.
        await IsMalformedAsync<UsePortal>(tcp, p => p.TargetWorldId = new string('é', UsePortal.MaxTargetWorldId)).ConfigureAwait(true);

        // Items: more lines than a parcel or a sale takes.
        await IsMalformedAsync<SendMail>(tcp, p => (p.Recipient, p.Text, p.Items) = ("someone", "hi", Lines(SendMail.MaxItems + 1))).ConfigureAwait(true);
        await IsMalformedAsync<SellItemsToTrader>(tcp, p => p.Items = Lines(SellItemsToTrader.MaxItems + 1)).ConfigureAwait(true);

        // Adventures.
        await IsMalformedAsync<SelectTitle>(tcp, p => p.TitleId = new string('é', SelectTitle.MaxTitleId)).ConfigureAwait(true);

        // Social: a line too long for chat.
        await IsMalformedAsync<SendChatLine>(tcp, p => (p.TargetName, p.Text) = (string.Empty, new string('a', SendChatLine.MaxText + 1))).ConfigureAwait(true);
    }

    [Fact]
    public async Task AWaitingRequest_EndsAtOnce_WithARefusalThePlayerReads()
    {
        RefusingHost host = await RefusingHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = host.TcpPort }, new PathOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(true);
        string refused = RefusalWording.RefusedRequest(tooFast: false, GameText.Get(RequestRejections.InvalidKey));
        string tooLong = new('a', CheckProfileStatus.MaxProfileName + 1);

        Stopwatch clock = Stopwatch.StartNew();
        ProfileStatusOutcome outcome = await client.CheckProfileStatusAsync("127.0.0.1", host.TcpPort, tooLong).ConfigureAwait(true);

        outcome.Message.Should().Be(refused);
        clock.Elapsed.Should().BeLessThan(s_atOnce);
    }

    [Fact]
    public async Task ARequestNobodyWaitsFor_RaisesANotice()
    {
        RefusingHost host = await RefusingHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = Transport();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", host.TcpPort, static () => { }, CancellationToken.None).ConfigureAwait(true);
        TaskCompletionSource<HudNotice> said = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RefusalNotices notices = new(notice => said.TrySetResult(notice), static () => 0L);
        using CompositeSubscription subscriptions = new();
        notices.Subscribe(tcp, subscriptions);

        Stopwatch clock = Stopwatch.StartNew();
        using PacketScope<SendChatLine> line = PacketFactory<SendChatLine>.Acquire();
        line.Value.Channel = ChatChannel.World;
        line.Value.TargetName = string.Empty;
        line.Value.Text = new string('a', SendChatLine.MaxText + 1);
        await tcp.SendAsync(line.Value, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(true);

        HudNotice notice = await Eventually.CompletesAsync(said.Task, "the server refuses the line").ConfigureAwait(true);
        notice.Text.Should().Be(GameText.Get(RequestRejections.InvalidKey));
        clock.Elapsed.Should().BeLessThan(s_atOnce);
    }

    private static BagItemWire[] Lines(int count)
    {
        BagItemWire[] lines = new BagItemWire[count];
        for (int i = 0; i < count; i++)
        {
            lines[i] = BagItemWire.Create();
        }

        return lines;
    }

    // Sends the packet as a modified client would and waits for the directive that answers it.
    private static async Task IsMalformedAsync<TPacket>(TcpSession tcp, Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
        fill(lease.Value);
        ushort sequenceId = tcp.NextSequenceId();
        PacketHeader header = lease.Value.Header;
        header.SequenceId = sequenceId;
        lease.Value.Header = header;

        TaskCompletionSource<(ControlType Type, ProtocolReason Reason, uint OpCode)> answered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable directives = tcp.On<Directive>(directive =>
        {
            if (directive.Header.SequenceId == sequenceId)
            {
                _ = answered.TrySetResult((directive.Type, directive.Reason, directive.Arg0));
            }
        });
        await tcp.SendAsync(lease.Value, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);

        (ControlType type, ProtocolReason reason, uint opCode) = await Eventually.CompletesAsync(answered.Task, "the dispatcher answers " + typeof(TPacket).Name).ConfigureAwait(false);
        type.Should().Be(ControlType.FAIL, typeof(TPacket).Name);
        reason.Should().Be(ProtocolReason.MALFORMED_PACKET, typeof(TPacket).Name);
        opCode.Should().Be(TPacket.StaticOpCode, typeof(TPacket).Name);
    }

    private static ServerConnection Transport() => new(null, (_, _) => { }, (_, _) => { }, _ => { }, new ManualClock(), CancellationToken.None);
}
