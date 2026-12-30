// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed partial class WorldGameplaySceneInputTests
{
    public enum DragEnd
    {
        Release,
        Escape,
        AnotherWindowsKey,
        LeavingTheWorld,
        Death,
    }

    [Theory]
    [InlineData(DragEnd.Release)]
    [InlineData(DragEnd.Escape)]
    [InlineData(DragEnd.AnotherWindowsKey)]
    [InlineData(DragEnd.LeavingTheWorld)]
    [InlineData(DragEnd.Death)]
    public void VolumeSlider_HeldOverAWorld_FollowsThePointerAndIsWrittenOnceWhenTheDragEnds(DragEnd end)
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-drag-{Guid.NewGuid():N}.ini");
        try
        {
            using MenuFlow flow = this.BuildFlow(files: SettingsFiles.At(path));
            using WorldGameplayScene scene = new(flow);
            scene.Load(_context);
            scene.Enter(_context);
            AudioSettings audio = flow.Files.Settings.Settings.Audio;
            scene.HudRenderer!.OpenSettings();
            this.Pointer(scene, Middle(SettingsRects.MenuAudio(1280, 720)), down: true, wasDown: false);
            this.Pointer(scene, Middle(SettingsRects.MenuAudio(1280, 720)), down: false, wasDown: true);
            RectangleF master = SettingsRects.AudioRow(1280, 720, 0);

            this.Pointer(scene, Middle(master), down: true, wasDown: false);
            audio.MasterVolume.Should().Be(50);
            Vector2 left = new(master.X - 60f, master.Y - 90f);
            this.Pointer(scene, left, down: true, wasDown: true);

            audio.MasterVolume.Should().Be(0, "a held slider follows the pointer");
            File.Exists(path).Should().BeFalse("nothing is written while it is held");

            switch (end)
            {
                case DragEnd.Release:
                    this.Pointer(scene, Middle(master), down: false, wasDown: true);
                    break;
                case DragEnd.Escape:
                    this.KeyWhileHeld(scene, Key.Escape, left);
                    break;
                case DragEnd.AnotherWindowsKey:
                    this.KeyWhileHeld(scene, Key.E, left);
                    break;
                case DragEnd.Death:
                    _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
                    this.Pointer(scene, left, down: true, wasDown: true);
                    break;
                case DragEnd.LeavingTheWorld:
                default:
                    scene.Leave(_context);
                    break;
            }

            File.ReadAllText(path).Should().Contain("audio.master_volume = 0");
            File.Delete(path);
            if (end != DragEnd.LeavingTheWorld)
            {
                this.Pointer(scene, new Vector2(master.Right, master.Y), down: true, wasDown: true);
                this.Pointer(scene, new Vector2(master.Right, master.Y), down: false, wasDown: true);
            }

            audio.MasterVolume.Should().Be(0, "the drag is over");
            File.Exists(path).Should().BeFalse("one drag is one write");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void VolumeSlider_OverAWorld_IsReachedByTabAndMovedByLeftAndRight()
    {
        using MenuFlow flow = this.BuildFlow();
        using WorldGameplayScene scene = new(flow);
        scene.Load(_context);
        scene.Enter(_context);
        AudioSettings audio = flow.Files.Settings.Settings.Audio;
        audio.MasterVolume = 50;
        scene.HudRenderer!.OpenSettings();
        this.Pointer(scene, Middle(SettingsRects.MenuAudio(1280, 720)), down: true, wasDown: false);
        this.Pointer(scene, Middle(SettingsRects.MenuAudio(1280, 720)), down: false, wasDown: true);

        this.Tap(scene, Key.Tab);
        this.Typed(scene, EditingKey.Left);
        audio.MasterVolume.Should().Be(45, "Left moves the focused slider by the menu's step");
        this.Typed(scene, EditingKey.Right);
        this.Typed(scene, EditingKey.Right);
        audio.MasterVolume.Should().Be(55);

        this.Tap(scene, Key.Enter);

        audio.MasterVolume.Should().Be(55, "Enter has no value to give a slider");
        scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeTrue();
    }

    private void Tap(WorldGameplayScene scene, Key key)
    {
        bool[] keys = new bool[512];
        keys[(int)key] = true;
        _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        scene.Update(_context, 0.016);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        scene.Update(_context, 0.016);
    }

    private void Typed(WorldGameplayScene scene, EditingKey key)
    {
        _input.EditingKeyTyped += Raise.Event<Action<EditingKeyPress>>(new EditingKeyPress(key));
        scene.Update(_context, 0.016);
    }

    private static Vector2 Middle(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private void Pointer(WorldGameplayScene scene, Vector2 at, bool down, bool wasDown)
    {
        bool[] current = new bool[8];
        bool[] previous = new bool[8];
        current[(int)MouseButton.Left] = down;
        previous[(int)MouseButton.Left] = wasDown;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, current, previous);
        scene.Update(_context, 0.016);
    }

    // The button stays down through the key.
    private void KeyWhileHeld(WorldGameplayScene scene, Key key, Vector2 at)
    {
        bool[] keys = new bool[512];
        keys[(int)key] = true;
        _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        this.Pointer(scene, at, down: true, wasDown: true);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);

        // A window that another one replaced is gone by the next frame.
        this.Pointer(scene, at, down: true, wasDown: true);
    }
}
