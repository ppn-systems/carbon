// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Tests.Fakes;
using Carbon.ScreenshotTool;
using Carbon.ScreenshotTool.Drivers;
using Carbon.ScreenshotTool.Previews;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The orders between the capture's drivers that matter.</summary>
public sealed class CaptureDriverOrderTests
{
    [Fact]
    public void Create_SteeringOrder_IsSubjectThenVoyageThenFishing()
    {
        List<Type> order = [.. Drivers().Select(driver => driver.GetType())];

        order.IndexOf(typeof(CaptureSubject)).Should().BeLessThan(order.IndexOf(typeof(VoyageCaptureDriver)));
        order.IndexOf(typeof(VoyageCaptureDriver)).Should().BeLessThan(order.IndexOf(typeof(FishingCaptureDriver)));
        order[0].Should().Be<CaptureSubject>("the wait is asked up the list, so the subject judges last");
        order[^1].Should().Be<ModalDriver>("a window is opened after the drivers that stage their own");
    }

    [Fact]
    public void Update_WhileTheArmourIsNotWorn_DoesNotTakeTheFlight()
    {
        IWorldSession session = QuietWorld.For<IWorldSession>();
        CaptureSetup setup = new(session, Hud: null!, new AutomationOptions(), new PathOptions(), ToolWords.Read(static name => name switch
        {
            "CARBON_EQUIP_ARMOR" => "1",
            "CARBON_CAPTURE_TRAVEL" => "overworld",
            _ => null,
        }));
        EquipArmorDriver equip = new(setup);
        TravelCaptureDriver travel = new(setup, equip);

        equip.IsDressing(60).Should().BeTrue("nothing is worn yet");
        travel.Update(60);

        _ = session.DidNotReceive().IsReady;
    }

    [Fact]
    public void Steer_EachDriver_GetsTheMoveOfTheOneBefore()
    {
        CaptureDrivers drivers = new([new Probe(x: 1f), new Probe(x: 10f)]);

        drivers.Steer(Vector2.Zero, [], Vector2.Zero).X.Should().Be(10f, "1 goes in the second, which answers ten times it");
    }

    [Fact]
    public void IsCaptureWaiting_ADriverFurtherDownWaits_TheOnesAboveAreNotAsked()
    {
        Probe first = new(x: 0f) { Waits = false };
        Probe second = new(x: 0f) { Waits = true };
        CaptureDrivers drivers = new([first, second]);

        drivers.IsCaptureWaiting(default).Should().BeTrue();

        first.Asked.Should().Be(0);
    }

    [Fact]
    public void Refusal_SceneCheckAndDriverBothSpeak_TheSceneCheckWins()
    {
        CaptureDrivers drivers = new([new Probe(x: 0f) { Says = "the driver" }]);

        drivers.Refusal("the scene").Should().Be("the scene");
        drivers.Refusal(null).Should().Be("the driver");
    }

    private static IReadOnlyList<CaptureDriver> Drivers()
    {
        CaptureSetup setup = new(QuietWorld.For<IWorldSession>(), Hud: null!, new AutomationOptions(), new PathOptions(), ToolWords.Read(static _ => null));
        PreviewSeed seed = new(setup.Session, Hud: null!, setup.Words, string.Empty, string.Empty);
        return DriverList.Create(setup, PreviewList.Create(seed));
    }

    private sealed class Probe(float x) : CaptureDriver
    {
        public bool Waits { get; init; }

        public int Asked { get; private set; }

        public string? Says { get; init; }

        public override string? Failure => this.Says;

        public override Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player) =>
            move == Vector2.Zero ? new Vector2(x, 0f) : move * x;

        public override bool IsCaptureWaiting(in CaptureFrame view)
        {
            this.Asked++;
            return this.Waits;
        }
    }
}
