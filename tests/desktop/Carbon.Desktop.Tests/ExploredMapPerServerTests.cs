// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Menu;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Each server and local world keeps its own explored map (ADR-116 D1 to D3).</summary>
public sealed class ExploredMapPerServerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-places-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void PinsStayOnTheirOwnServer()
    {
        this.SavePin("server:alpha.example:57207");

        this.PinsAt("server:beta.example:57207").Should().Be(0);
        this.PinsAt("server:alpha.example:57208").Should().Be(0);
        this.PinsAt("server:alpha.example:57207").Should().Be(1);
    }

    [Theory]
    [InlineData("server:a.b:1", "server:a_b:1")]
    [InlineData("server:a_2eb:1", "server:a.b:1")]
    [InlineData("world:Home", "world:home")]
    public void PlacesThatDifferNeverShareAFile(string first, string second)
    {
        this.SavePin(first);

        this.PinsAt(second).Should().Be(0);
        string name = Path.GetFileName(Directory.GetFiles(_dir, "*.cmap").Should().ContainSingle().Subject);
        name.Should().MatchRegex("^[a-z0-9_@.-]+$");
    }

    [Fact]
    public void LongAddresses_StillGiveTwoShortNames()
    {
        string host = new('a', 250);

        this.SavePin($"server:{host}:1");
        this.SavePin($"server:{host}:2");

        string[] files = Directory.GetFiles(_dir, "*.cmap");
        files.Should().HaveCount(2);
        files.Select(f => Path.GetFileName(f).Length).Should().OnlyContain(length => length < 200);
    }

    [Fact]
    public void AFileWithoutAPlace_IsNeitherReadNorDeleted()
    {
        this.SavePin(string.Empty);
        string old = Directory.GetFiles(_dir, "*.cmap").Should().ContainSingle().Subject;

        this.PinsAt("server:alpha.example:57207").Should().Be(0);

        File.Exists(old).Should().BeTrue();
    }

    [Fact]
    public void PlayPlace_NamesAServerByAddressAndALocalWorldById()
    {
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = QuietWorld.For<IWorldSession>(),
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 57207),
            Probe = Substitute.For<IServerProbe>(),
        }.Build();

        flow.Entrance.Target.SelectedServer = new GameServer("x", "Far", "Far.Example", 5000);
        flow.Entrance.Target.PlayPlace.Should().Be("server:far.example:5000");

        flow.Entrance.Target.PlayLocally(new FileLocalWorldStore(_dir).Create("Home", 1UL));
        flow.Entrance.Target.PlayPlace.Should().Be($"world:{flow.Entrance.Target.ActiveLocalWorld!.Id}");
    }

    private ExploredMap Archive(string place)
    {
        ExploredMap archive = new(_dir) { Place = place };
        archive.BindWorld(1337UL, "aria");
        archive.TakeLoadedMap(wait: true);
        return archive;
    }

    private void SavePin(string place)
    {
        ExploredMap archive = this.Archive(place);
        _ = archive.Pins.Add(1f, 2f, MapPinIconKind.Home, "Base");
        archive.TrySave(force: true);
    }

    private int PinsAt(string place) => this.Archive(place).Pins.Count;
}
