// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Worlds;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An open world form builds no text in a frame that changes nothing.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public void WorldForm_InAFrameThatChangesNothing_AllocatesNothing()
    {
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
        MenuStep step = default;

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 600, _ => step = form.Update(in frame));

        step.Should().Be(default(MenuStep), "nothing was pressed");
        window.Bytes.Should().Be(0, window.ToString());
    }
}
