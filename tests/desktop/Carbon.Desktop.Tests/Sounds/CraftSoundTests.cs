// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>A craft that was asked for is heard when its goods arrive, and each further piece of an open furnace (prompt 337 D6).</summary>
public sealed class CraftSoundTests
{
    private const uint Plank = 12;
    private const uint Stone = 13;
    private const float Frame = 0.05f;

    private readonly SoundHarness _harness = new();
    private readonly CraftWatch _watch = new();
    private readonly ItemSlot[] _bag = [new(Plank, 1), default, default];

    [Fact]
    public void A_craft_that_arrives_rings_once()
    {
        this.Look();
        _watch.Await(Plank, _bag);
        this.Look();
        _harness.Sound.Started.Should().BeEmpty("nothing rings at the press");

        _bag[1] = new ItemSlot(Plank, 5);
        this.Look();
        this.Look();

        _harness.Sound.Started.Should().Equal("craft_done");
    }

    [Fact]
    public void A_refused_craft_is_silent()
    {
        _watch.Await(Plank, _bag);
        for (int i = 0; i < 80; i++)
        {
            this.Look();
        }

        // Longer than the wait: the same thing that arrives now was picked up.
        _bag[1] = new ItemSlot(Plank, 5);
        this.Look();

        _harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void An_item_picked_up_beside_the_bench_is_no_craft()
    {
        this.Look();
        _bag[1] = new ItemSlot(Plank, 1);
        this.Look();
        _watch.Await(Plank, _bag);
        _bag[2] = new ItemSlot(Stone, 3);
        this.Look();

        _harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void A_smelted_piece_rings_while_the_window_is_open()
    {
        this.Furnace(new FurnaceOutput(1, 1, 3));
        _harness.Sound.Started.Should().BeEmpty("what lay ready when the window opened is no news");

        this.Furnace(new FurnaceOutput(1, 1, 4));
        this.Furnace(new FurnaceOutput(1, 1, 5));
        _harness.Sound.Started.Should().Equal(["smelt_done"], "no two within a second");

        _harness.Run(1f);
        this.Furnace(new FurnaceOutput(1, 1, 6));
        this.Furnace(new FurnaceOutput(1, 1, 0));
        this.Furnace(new FurnaceOutput(2, 1, 8));
        this.Furnace(null);
        this.Furnace(new FurnaceOutput(2, 1, 9));

        _harness.Sound.Started.Should().Equal("smelt_done", "smelt_done");
    }

    private void Look()
    {
        _watch.Look(_bag, Frame);
        _harness.World.Made = new MadeGoods(_watch.Done, null);
        _harness.Step(Frame);
    }

    private void Furnace(FurnaceOutput? output)
    {
        _harness.World.Made = new MadeGoods(0, output);
        _harness.Step(Frame);
    }
}
