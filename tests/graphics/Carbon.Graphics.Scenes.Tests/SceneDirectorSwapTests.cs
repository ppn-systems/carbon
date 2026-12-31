// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Graphics.Scenes.Tests;

/// <summary>The director holds one scene: the next one replaces it, and each is mounted and released once.</summary>
public sealed class SceneDirectorSwapTests
{
    private sealed class RecordingScene(string name, List<string> calls) : GameScene(name)
    {
        public override void Load(SceneContext context)
        {
            base.Load(context);
            calls.Add($"{this.Name} load");
        }

        public override void Enter(SceneContext context) => calls.Add($"{this.Name} enter");

        public override void Update(SceneContext context, double dt) => calls.Add($"{this.Name} update");

        public override void Leave(SceneContext context) => calls.Add($"{this.Name} leave");

        public override void Unload(SceneContext context)
        {
            base.Unload(context);
            calls.Add($"{this.Name} unload");
        }

        protected override void Dispose(bool disposing)
        {
            calls.Add($"{this.Name} dispose");
            base.Dispose(disposing);
        }
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposed by SceneDirector")]
    public void ChangeScene_ReplacesTheSceneAndReleasesEachOnce()
    {
        List<string> calls = [];
        RecordingScene menu = new("menu", calls);
        RecordingScene world = new("world", calls);

        using (SceneDirector director = new(Substitute.For<IGameWindow>(), new Camera2D(800f, 600f)))
        {
            director.ChangeScene(menu);
            director.CurrentScene.Should().BeSameAs(menu);
            director.ChangeScene(world);
            director.CurrentScene.Should().BeSameAs(world);
            director.Update(0.016);
        }

        calls.Should().Equal(
            "menu load", "menu enter",
            "menu leave", "menu unload", "menu dispose",
            "world load", "world enter", "world update",
            "world leave", "world unload", "world dispose");
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Never mounted")]
    public void Dispose_ThenOperationalCalls_ThrowsObjectDisposedException()
    {
        SceneDirector director = new(Substitute.For<IGameWindow>(), new Camera2D(800f, 600f));

        director.Dispose();
        director.Dispose();

        FluentActions.Invoking(() => director.Update(0.016)).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => director.ChangeScene(new RecordingScene("late", []))).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => director.Resize(1024, 768)).Should().Throw<ObjectDisposedException>();
    }
}
