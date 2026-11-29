// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Management;
using Carbon.Graphics.Windowing.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Graphics.Scenes.Tests;

public sealed class SceneDirectorModalTests
{
    private sealed class DummyScene : GameScene
    {
        public bool Loaded { get; private set; }
        public bool Entered { get; private set; }
        public bool Left { get; private set; }
        public bool Unloaded { get; private set; }

        public DummyScene(string name) : base(name) { }

        public override void Load(SceneContext context)
        {
            base.Load(context);
            this.Loaded = true;
        }

        public override void Enter(SceneContext context)
        {
            base.Enter(context);
            this.Entered = true;
        }

        public override void Leave(SceneContext context)
        {
            base.Leave(context);
            this.Left = true;
        }

        public override void Unload(SceneContext context)
        {
            base.Unload(context);
            this.Unloaded = true;
        }
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposed by SceneDirector")]
    public void PushAndPopScene_ShouldManageModalHierarchyCorrectly()
    {
        IGameWindow fakeWindow = Substitute.For<IGameWindow>();
        Camera2D camera = new(800f, 600f);

        using SceneDirector stack = new(fakeWindow, camera);

        DummyScene baseScene = new("BaseWorld");
        DummyScene inventoryModal = new("InventoryModal");

        // Push base scene
        stack.PushScene(baseScene);
        stack.SceneCount.Should().Be(1);
        stack.CurrentScene.Should().BeSameAs(baseScene);
        baseScene.Loaded.Should().BeTrue();
        baseScene.Entered.Should().BeTrue();

        // Push modal inventory on top
        stack.PushScene(inventoryModal);
        stack.SceneCount.Should().Be(2);
        stack.CurrentScene.Should().BeSameAs(inventoryModal);
        inventoryModal.Loaded.Should().BeTrue();
        inventoryModal.Entered.Should().BeTrue();

        // Pop modal inventory
        bool popped = stack.PopScene();
        popped.Should().BeTrue();
        stack.SceneCount.Should().Be(1);
        stack.CurrentScene.Should().BeSameAs(baseScene);
        inventoryModal.Left.Should().BeTrue();
        inventoryModal.Unloaded.Should().BeTrue();

        // Cannot pop the root/last remaining scene
        bool popRoot = stack.PopScene();
        popRoot.Should().BeFalse();
        stack.SceneCount.Should().Be(1);
    }

    [Fact]
    public void Dispose_ThenOperationalCalls_ThrowsObjectDisposedException()
    {
        IGameWindow fakeWindow = Substitute.For<IGameWindow>();
        Camera2D camera = new(800f, 600f);
        SceneDirector director = new(fakeWindow, camera);

        director.Dispose();
        director.Dispose();

        FluentActions.Invoking(() => director.Update(0.016)).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(director.PopScene).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => director.Resize(1024, 768)).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => director.ChangeScene<ParameterlessScene>()).Should().Throw<ObjectDisposedException>();
    }

    private sealed class ParameterlessScene : GameScene;
}
