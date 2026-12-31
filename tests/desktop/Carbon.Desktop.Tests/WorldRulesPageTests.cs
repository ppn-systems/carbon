// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Worlds;
using Carbon.Economy.Rules;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The page of a world's rules: reached from the form, changed by keys or pointer, and kept with the world.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public void WorldRules_ByKeys_AreChangedKeptAndLaunched()
    {
        LocalWorldEntry alpha = _worlds.Create("Alpha Realm", 1111UL);
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenEditMode(alpha);

        this.PressOn(scene, Key.Tab);
        while (scene.Form.Focus != WorldFormStop.Rules)
        {
            this.PressOn(scene, Key.Tab);
        }

        this.PressOn(scene, Key.Enter);
        scene.Rules.Focus.Should().Be(WorldRulesStop.Difficulty);
        this.PressOn(scene, Key.Right);
        this.PressOn(scene, Key.Down);
        this.PressOn(scene, Key.Right);
        this.PressOn(scene, Key.Escape);
        scene.IsEditMode.Should().BeTrue("Escape on the rules page goes back to the form, with what was typed");
        this.PressOn(scene, Key.Tab, shift: true);

        while (scene.Form.Focus != WorldFormStop.Confirm)
        {
            this.PressOn(scene, Key.Tab);
        }

        this.PressOn(scene, Key.Enter);

        WorldRules kept = _worlds.List().Should().ContainSingle().Which.Rules;
        kept.Should().Be(new WorldRules { Difficulty = Difficulty.Harsh, PowerRate = 2 });
        (System.Diagnostics.ProcessStartInfo start, _, _, _) =
            LocalHostLaunchOptions.CreateStartInfo("host", ".", _worlds.List().Single());
        start.Environment.Where(pair => pair.Key.StartsWith("CARBON_SINGLEPLAYER_", System.StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => pair.Value).Should().Contain("CARBON_SINGLEPLAYER_DIFFICULTY", "harsh")
            .And.Contain("CARBON_SINGLEPLAYER_POWER_RATE", "2").And.Contain("CARBON_SINGLEPLAYER_GROWTH_RATE", "1")
            .And.Contain("CARBON_SINGLEPLAYER_TRAINING_RATE", "1").And.Contain("CARBON_SINGLEPLAYER_FESTIVAL", "calendar");
    }

    [Fact]
    public void WorldRules_ByPointer_AreChangedAndLeftByDone()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        scene.Update(_context, 0.016);

        this.ClickOn(scene, CenterOf(scene.Form.RulesButtonBounds));
        this.ClickOn(scene, CenterOf(scene.Rules.Controls[WorldRule.Growth].NextBounds));
        this.ClickOn(scene, CenterOf(scene.Rules.Controls[WorldRule.Festival].PrevBounds));
        this.ClickOn(scene, CenterOf(scene.Rules.DoneButtonBounds));

        scene.IsCreateMode.Should().BeTrue();
        scene.Form.Draft.Rules.GrowthRate.Should().Be(2);
        scene.Form.Draft.Rules.Festival.Should().NotBeNull("the pointer stepped the festival off the calendar");
    }

    [Fact]
    public void WorldRules_InAFrameThatChangesNothing_AllocatesNothing()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();
        WorldRulesPage page = scene.Rules;
        page.Load();
        _ = page.Layout(1280, 76f, 596f);
        MenuFrame frame = new(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            Vector2.Zero,
            LeftDown: false,
            LeftPressed: false,
            Wheel: 0f,
            Dt: 0.016f,
            Time: 0f);
        MenuStep step = default;

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 600, _ => step = page.Update(in frame));

        step.Should().Be(default(MenuStep), "nothing was pressed");
        window.Bytes.Should().Be(0, window.ToString());
    }

    private void PressOn(SingleplayerWorldScene scene, Key key, bool shift = false)
    {
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Press(key);
        if (shift)
        {
            bool[] keys = new bool[512];
            keys[(int)key] = true;
            keys[(int)Key.ShiftLeft] = true;
            _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        }

        scene.Update(_context, 0.016);
        this.ClearInput();
    }

    private void ClickOn(SingleplayerWorldScene scene, Vector2 at)
    {
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Click(at);
        scene.Update(_context, 0.016);
        this.ClearInput();
        scene.Update(_context, 0.016);
    }
}
