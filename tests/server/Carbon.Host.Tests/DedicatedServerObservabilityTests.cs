// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Composition.Steps;
using Carbon.Runtime.Networking;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Security;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using Nalix.Hosting;
using Nalix.Observability;
using Nalix.Observability.Contracts;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Dedicated servers wire <c>UseObservability</c> in <see cref="NetworkComposition.Build"/>, while local singleplayer worlds do not (ADR-190).
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class DedicatedServerObservabilityTests
{
    [Fact]
    public void ObservabilityFor_DedicatedAndSingleplayerLaunches_EnablesOnlyOnDedicatedServer()
    {
        ServerLaunch dedicated = new()
        {
            Database = new DatabaseSettings { Directory = "test_db" },
            WorldSeed = 1UL,
            Listeners = new ListenerSettings { UdpPort = 57208 },
            Content = new ContentSettings { ConfigDirectory = string.Empty, ModsDirectory = string.Empty, HotReload = false },
            Entropy = new GameplayEntropySettings { EpochSeconds = 3600 },
            Accounts = new AccountSettings { Owners = string.Empty, MaxRegistrationsPerAddress = 0 },
            Singleplayer = null,
        };
        ServerLaunch singleplayer = dedicated with
        {
            Singleplayer = new SingleplayerSettings { Secret = "0123456789abcdef" },
        };

        ServerFolders folders = HostFolders.Resolve(dedicated).Folders;
        ObservabilityPaths? dedicatedPaths = NetworkStep.ObservabilityFor(dedicated, folders);
        ObservabilityPaths? singleplayerPaths = NetworkStep.ObservabilityFor(singleplayer, folders);

        dedicatedPaths.Should().NotBeNull();
        dedicatedPaths!.Value.PrivateKeyPath.Should().Be(ObservabilityKey.DefaultPath);
        dedicatedPaths.Value.HistoryDirectory.Should().EndWith("observability-history");
        singleplayerPaths.Should().BeNull();
        HostFolders.Resolve(singleplayer).Folders.Observability.Should().BeNull();
    }

    [Fact]
    public async Task Build_DedicatedServerWithObservability_GeneratesKeyAndServesProcessObservationOverTcp()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"carbon-obs-{Guid.NewGuid():N}");
        ObservabilityPaths paths = new(Path.Combine(tempRoot, "observability.private"), Path.Combine(tempRoot, "history"));
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            SessionTransportRegistry registry = new();
            ListenerSettings listeners = new() { TcpPort = FreeTcpPort(), UdpPort = FreeUdpPort(), WebSocketPort = 0 };
            NetworkApplication app = BuildHost(listeners, registry, paths);
            await using (app.ConfigureAwait(true))
            {
                await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

                File.Exists(paths.PrivateKeyPath).Should().BeTrue("UseObservability creates the administrative key file when missing");

                TcpSession tcp = new(
                    new TransportOptions
                    {
                        Address = "127.0.0.1",
                        Port = listeners.TcpPort!.Value,
                        AllowTofu = true,
                        PersistTofuKey = false,
                        EncryptRequestsByDefault = true,
                    },
                    null);
                await using (tcp.ConfigureAwait(true))
                {
                    using CancellationTokenSource deadline = new(Eventually.Limit);
                    _ = await tcp.ConnectWithResumeAsync("127.0.0.1", listeners.TcpPort!.Value, deadline.Token).ConfigureAwait(true);

                    RequestOptions requestOptions = RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);
                    using ObservabilityAccess accessRequest = PacketBase<ObservabilityAccess>.Create();
                    accessRequest.Initialize(ObservabilityAccessStage.REQUEST, accessKey: ObservabilityKey.Current);
                    using ObservabilityAccess accessResponse = await tcp
                        .RequestAsync<ObservabilityAccess>(accessRequest, requestOptions, predicate: null, deadline.Token)
                        .ConfigureAwait(true);

                    accessResponse.Stage.Should().Be(ObservabilityAccessStage.RESPONSE);
                    accessResponse.Reason.Should().Be(ProtocolReason.NONE);
                    accessResponse.AccessLevel.Should().Be(PermissionLevel.OBSERVER);

                    using RuntimeObservation obsRequest = PacketBase<RuntimeObservation>.Create();
                    obsRequest.Initialize(RuntimeObservationStage.REQUEST, RuntimeObservationTargets.PROCESS);

                    List<RuntimeObservation> chunks = [];
                    await foreach (RuntimeObservation chunk in tcp
                        .StreamAsync<RuntimeObservation>(obsRequest, requestOptions, deadline.Token, requestOptions.TimeoutMs)
                        .ConfigureAwait(true))
                    {
                        chunks.Add(chunk);
                    }

                    try
                    {
                        chunks.Should().NotBeEmpty();
                        chunks[0].Reason.Should().Be(ProtocolReason.NONE);
                        chunks[0].ObservationData.IsEmpty.Should().BeFalse();

                        using JsonDocument document = JsonDocument.Parse(chunks[0].ObservationData);
                        document.RootElement.TryGetProperty(RuntimeObservationSections.Process, out JsonElement processSection).Should().BeTrue();
                        processSection.ValueKind.Should().Be(JsonValueKind.Object);
                    }
                    finally
                    {
                        foreach (RuntimeObservation chunk in chunks)
                        {
                            chunk.Dispose();
                        }
                    }
                }
            }
        }
        finally
        {
            PacketRegistry.Configure(null);
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Build_LocalWorldWithoutObservability_CreatesNoKeyFileAndRefusesObservabilityAccess()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"carbon-obs-off-{Guid.NewGuid():N}");
        string unusedKeyPath = Path.Combine(tempRoot, "observability.private");
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            SessionTransportRegistry registry = new();
            ListenerSettings listeners = new() { TcpPort = FreeTcpPort(), UdpPort = FreeUdpPort(), WebSocketPort = 0 };
            NetworkApplication app = BuildHost(listeners, registry, observability: null);
            await using (app.ConfigureAwait(true))
            {
                await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

                File.Exists(unusedKeyPath).Should().BeFalse();

                TcpSession tcp = new(
                    new TransportOptions
                    {
                        Address = "127.0.0.1",
                        Port = listeners.TcpPort!.Value,
                        AllowTofu = true,
                        PersistTofuKey = false,
                        EncryptRequestsByDefault = true,
                    },
                    null);
                await using (tcp.ConfigureAwait(true))
                {
                    using CancellationTokenSource deadline = new(Eventually.Limit);
                    _ = await tcp.ConnectWithResumeAsync("127.0.0.1", listeners.TcpPort!.Value, deadline.Token).ConfigureAwait(true);

                    RequestOptions requestOptions = RequestOptions.Default.WithTimeout(2_000).WithEncrypt(true).WithFailOnDirective(true);
                    using ObservabilityAccess accessRequest = PacketBase<ObservabilityAccess>.Create();
                    accessRequest.Initialize(ObservabilityAccessStage.REQUEST, accessKey: ObservabilityKey.Current);

                    Func<Task> act = async () =>
                    {
                        using ObservabilityAccess _ = await tcp
                            .RequestAsync<ObservabilityAccess>(accessRequest, requestOptions, predicate: null, deadline.Token)
                            .ConfigureAwait(true);
                    };

                    _ = await act.Should().ThrowAsync<TimeoutException>().ConfigureAwait(true);
                }
            }
        }
        finally
        {
            PacketRegistry.Configure(null);
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static NetworkApplication BuildHost(
        ListenerSettings listeners,
        SessionTransportRegistry registry,
        ObservabilityPaths? observability) =>
        new TestHostNetwork(
            listeners,
            new AccountServices(
                NSubstitute.Substitute.For<IAccountSignIn>(),
                NSubstitute.Substitute.For<IRememberTokens>(),
                NSubstitute.Substitute.For<IAccountRegistration>(),
                NSubstitute.Substitute.For<IAccountCharacters>()),
            TestWorld.CreateDirectory(new TestSinks(), static dependencies => dependencies),
            registry)
        {
            Observability = observability,
        }.Build();

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
