// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.CaptureHooks;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Status;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Entities;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.ScreenshotTool;
using Carbon.ScreenshotTool.Drivers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A frame in which nothing happens allocates nothing, however often it reads what is around it.</summary>
public sealed class QuietFrameAllocationTests
{
    private const long ClosureAndDelegateBytes = 24 + 64;

    [Fact]
    public async Task RemoteEntities_WithSomebodyInView_RebuildEveryFrameWithoutAllocating()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-quiet-frame-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));
                for (ulong id = 9001UL; id <= 9008UL; id++)
                {
                    using Contracts.Entities.Presence.S2C.EntityEnteredViewEvent spawn = new()
                    {
                        NetworkId = id,
                        Kind = EntityKind.Monster,
                        ArchetypeId = 101,
                        Name = "Wild Slime",
                        PositionX = 32f,
                        Radius = 7f,
                        CurrentHealth = 50f,
                        MaxHealth = 50f,
                        Level = 1,
                    };
                    session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
                }

                int seen = 0;
                AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 120, _ =>
                {
                    session.Update(1.0 / 60.0, Vector2.Zero, sprint: false);
                    IReadOnlyList<RemoteEntityView> views = session.RemoteEntities;
                    seen = views.Count;
                });

                seen.Should().Be(8);
                result.Bytes.Should().Be(0L, result.ToString());
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RemoteEntities_TwoHundredInView_RebuildEveryFrameWithoutAllocating()
    {
        using CrowdedWorld crowd = new();
        await using (crowd.Session.ConfigureAwait(true))
        {
            int seen = 0;
            AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 240, _ => seen = crowd.Frame());

            seen.Should().Be(CrowdedWorld.Figures);
            result.Bytes.Should().Be(0L, result.ToString());
        }
    }

    [Fact]
    public async Task Movement_WalkingTurningAndStandingForTenSeconds_AllocatesNothing()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-quiet-walk-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));
                Vector2[] turns = [Vector2.UnitX, Vector2.UnitY, -Vector2.UnitX, -Vector2.UnitY, Vector2.Zero];
                float furthest = 0f;

                // A round is ten seconds: two in each direction and two standing.
                AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 1800, frame =>
                {
                    session.Update(1.0 / 60.0, turns[frame / 120 % turns.Length], sprint: false);
                    furthest = MathF.Max(furthest, session.LocalPlayerInterpolatedPosition.Length());
                });

                furthest.Should().BeGreaterThan(100f, "the hero has to have walked");
                result.Bytes.Should().Be(0L, result.ToString());
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    [Fact]
    public void MatchClock_ASecondNotShownYet_CostsNothing()
    {
        _ = MatchClock.Format(TimeSpan.Zero);
        AllocationWindow window = AllocationProbe.Start();
        for (int second = 1; second <= 900; second++)
        {
            _ = MatchClock.Format(TimeSpan.FromSeconds(second));
        }

        AllocationResult result = window.Stop(900);

        result.Bytes.Should().Be(0L, result.ToString());
        MatchClock.Format(TimeSpan.FromSeconds(61.5)).Should().Be("1:02");
    }

    [Fact]
    public async Task MailPoll_EveryMinute_BuildsNothingForTheRequest()
    {
        using TcpListener silent = new(IPAddress.Loopback, 0);
        silent.Start();
        using TcpSession tcp = new(
            new TransportOptions { Address = "127.0.0.1", Port = (ushort)((IPEndPoint)silent.LocalEndpoint).Port },
            null);
        await tcp.ConnectAsync().ConfigureAwait(true);
        MailSession mail = new(Outbox.Over(tcp));
        bool sent = false;

        // What the transport costs for a send is its own affair. A page the player asks for names its page, so it is
        // written by a closure and a delegate made for it; the poll the clock asks for has to do without both.
        long asked = Quietest(() => sent = mail.TryOpen());
        long polled = Quietest(() => sent = mail.TryPoll());

        sent.Should().BeTrue();
        polled.Should().BeLessThanOrEqualTo(asked - ClosureAndDelegateBytes, $"a poll costs {polled} B, a request the player made {asked} B");
    }

    [Fact]
    public async Task CaptureTool_EveryFrame_BuildsNothingToAskWhetherItIsDone()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-quiet-capture-{Guid.NewGuid():N}");
        try
        {
            DesktopOptions options = new(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir } };
            MultiplayerSession session = new(options.Server, options.Paths);
            await using (session.ConfigureAwait(true))
            {
                using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudUiState());
                DesktopCaptureSession run = new(options.Paths, options.Automation, ToolWords.Read(static _ => null));
                run.Attach(session);
                IWorldSceneCapture capture = run.CreateWorldCapture(hud);
                SceneContext context = new(Substitute.For<IGameWindow>(), new Camera2D(1280f, 720f), Substitute.For<ISceneDirector>());
                IReadOnlyList<RemoteEntityView> nobody = [];
                static Vector2 ToScreen(Vector2 at) => at;
                void Frame(int _) => capture.AfterFrame(context, 1, otherInteractionsWaiting: true, nobody, default, ToScreen, playerDead: false);

                // Before the compiler has seen the frame often, it puts nothing on the stack: what a later run only
                // sometimes avoids shows here every time.
                AllocationResult result = AllocationProbe.Measure(10, warmupIterations: 1, Frame);

                result.Bytes.Should().Be(0L, result.ToString());
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    [Fact]
    public void RemoteEntities_TheFrameWalksThem_WithAnEnumeratorThatIsAValue()
    {
        // Whether the compiler keeps a heap enumerator off the heap changes from run to run; a value never goes there.
        Type entities = typeof(EntityRoster);

        entities.GetMethod(nameof(IEnumerable.GetEnumerator), Type.EmptyTypes)!.ReturnType.IsValueType.Should().BeTrue();
    }

    [Fact]
    public void VoyageDriver_ABoatSailingItsCourse_DoesNotReadThePlanAgainEveryFrame()
    {
        IWorldSession session = QuietWorld.For<IWorldSession>();
        session.IsReady.Returns(true);
        VoyageCaptureDriver rest = new(Capture(session, "CARBON_CAPTURE_VOYAGE", "rest:1,0"));
        VoyageCaptureDriver turn = new(Capture(session, "CARBON_CAPTURE_VOYAGE", "turn"));
        rest.Update(40);
        turn.Update(40);

        // Both ask the session the same, so what one costs above the other is its own.
        long resting = Quietest(() => _ = rest.Steer(Vector2.Zero, [], Vector2.Zero));
        long turning = Quietest(() => _ = turn.Steer(Vector2.Zero, [], Vector2.Zero));

        resting.Should().BeLessThanOrEqualTo(turning);
    }

    [Fact]
    public void FishingDriver_AScenarioThatDoesNotFish_SteersForNothing()
    {
        FishingCaptureDriver driver = new(Capture(QuietWorld.For<IWorldSession>(), "CARBON_CAPTURE_FISHING", plan: null));
        Vector2 steered = Vector2.Zero;

        // Every scene CI measures steers through this driver on every frame.
        AllocationResult result = AllocationProbe.Measure(10, warmupIterations: 1, _ => steered = driver.Steer(Vector2.UnitX, [], Vector2.Zero));

        result.Bytes.Should().Be(0L, result.ToString());
        steered.Should().Be(Vector2.UnitX);
    }

    private static CaptureSetup Capture(IWorldSession session, string word, string? plan) =>
        new(session, Hud: null!, new AutomationOptions(), TestMachine.Paths(), ToolWords.Read(name => name == word ? plan : null));

    // The least a call of several windows costs: a send that went asynchronous does not count.
    private static long Quietest(Action call)
    {
        AllocationResult? quietest = null;
        for (int window = 0; window < 10; window++)
        {
            quietest = AllocationProbe.Quieter(quietest, AllocationProbe.Measure(1, warmupIterations: 20, _ => call()));
        }

        return quietest!.Value.Bytes;
    }
}
