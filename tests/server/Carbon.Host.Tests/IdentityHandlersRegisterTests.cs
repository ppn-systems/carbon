// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Hosting.Composition.Accounts;
using NSubstitute;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Registration is limited per client address, so the handler has to pass the address on.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class IdentityHandlersRegisterTests
{
    [Fact]
    public async Task HandleRegister_PassesTheClientAddressToRegistration()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IAccountRegistration registration = Substitute.For<IAccountRegistration>();
            registration.RegisterAsync(default!, default!, default, default, default)
                .ReturnsForAnyArgs(Task.FromResult(new AuthOutcome(AuthStatus.Locked, Guid.Empty)));
            TestIdentityHandlers handlers = new(
                new AccountServices(Substitute.For<IAccountSignIn>(), Substitute.For<IRememberTokens>(), registration, Substitute.For<IAccountCharacters>()),
                Substitute.For<IWorldSessionGateway>(),
                Substitute.For<ISessionTransportRegistry>(),
                Substitute.For<IGameConfigStore>(),
                static () => null);

            INetworkEndpoint endpoint = Substitute.For<INetworkEndpoint>();
            endpoint.Address.Returns("203.0.113.5");
            IConnection connection = Substitute.For<IConnection>();
            connection.NetworkEndpoint.Returns(endpoint);

            IPacketContext<RegisterAccount> ctx = Substitute.For<IPacketContext<RegisterAccount>>();
            using RegisterAccount registerPacket = new()
            {
                Username = "newcomer",
                Password = "secret-pass",
                ClientProtocolVersion = WireProtocol.Version,
            };
            ctx.Packet.Returns(registerPacket);
            ctx.Connection.Returns(connection);
            ctx.Sender.Returns(Substitute.For<IPacketSender>());
            ctx.CancellationToken.Returns(CancellationToken.None);

            await handlers.SignIn.HandleRegisterAccountAsync(ctx).ConfigureAwait(true);

            await registration.Received(1)
                .RegisterAsync("newcomer", "secret-pass", WireProtocol.Version, "203.0.113.5", Arg.Any<CancellationToken>())
                .ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }
}
