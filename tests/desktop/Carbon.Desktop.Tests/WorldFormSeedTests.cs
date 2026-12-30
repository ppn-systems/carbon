// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Worlds;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The seed, its die and the land beside the world form.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public void WorldForm_OfANewWorld_BeginsWithADrawnSeed()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);

        scene.OpenCreateMode();

        ulong.TryParse(scene.Form.Controls.Seed.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed).Should().BeTrue();
        seed.Should().BePositive();
    }

    [Fact]
    public void WorldForm_TheDie_DrawsAnotherSeedByKeyAndByPointer()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        scene.Update(_context, 0.016);
        WorldFormControls controls = scene.Form.Controls;
        controls.Seed.Text = "typed";

        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Enter);

        scene.IsCreateMode.Should().BeTrue("Enter on the die draws and stays");
        _worlds.List().Should().BeEmpty();
        string drawn = controls.Seed.Text;
        drawn.Should().NotBe("typed").And.MatchRegex("^[0-9]+$");

        controls.Seed.Text = "typed";
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Click(CenterOf(controls.Dice.Bounds));
        scene.Update(_context, 0.016);

        controls.Seed.Text.Should().NotBe("typed").And.MatchRegex("^[0-9]+$");
    }

    [Fact]
    public void WorldForm_OfAnEditedWorld_HasNoDieAndKeepsItsSeedForThePicture()
    {
        LocalWorldEntry world = _worlds.Create("Alpha", 41UL, allowCheats: false, Contracts.Common.Sidecar.GameMode.Survival);
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);

        scene.OpenEditMode(world);
        scene.Update(_context, 0.016);

        scene.Form.Controls.Dice.Bounds.Width.Should().Be(0f);
        scene.Form.Controls.Seed.Text.Should().Be("41");
    }

    [Theory]
    [InlineData(1280)]
    [InlineData(820)]
    public void WorldForm_WithRoomForItsMap_CentresTheTwoAsOnePair(int width)
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        WorldFormPage form = scene.Form;

        _ = form.Layout(width, 76f, 596f);

        // The map's plate reaches six past the map on each side.
        float left = form.Controls.Name.Bounds.X;
        float right = width - (form.Land.Map.Right + 6f);
        form.Land.Map.Width.Should().BeGreaterThan(0f);
        right.Should().BeApproximately(left, 1f);
    }

    [Fact]
    public void WorldForm_WithNoRoomForAMap_CentresTheFormAlone()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        WorldFormPage form = scene.Form;

        _ = form.Layout(700, 76f, 596f);

        form.Land.Map.Width.Should().Be(0f);
        form.Controls.Name.Bounds.X.Should().Be(90f);
    }

    [Fact]
    public async Task WorldForm_WithItsPictureShown_AllocatesNothingInAnIdleFrame()
    {
        _localWorld.Land.Below(Arg.Any<ulong>()).Returns(new WorldGenerationConfig(3UL));
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        WorldFormPage form = scene.Form;
        _ = form.Layout(1280, 76f, 596f);
        MenuFrame frame = new(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            Vector2.Zero,
            LeftDown: false,
            LeftPressed: false,
            Wheel: 0f,
            Dt: 0.016f,
            Time: 0f);
        _ = form.Update(in frame);
        await Eventually.UntilAsync(() => form.Land.Preview.Picture is not null, "the picture is drawn", () => form.Update(in frame));

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 600, _ => form.Update(in frame));

        form.Land.Map.Width.Should().BeGreaterThan(0f);
        window.Bytes.Should().Be(0, window.ToString());
    }
}
