// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Data;
using Carbon.Simulation.World;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the session tells the scene arrives whichever way a frame of the world ends.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void ANoticeInThePauseMenu_ShowsAtOnce()
    {
        this.Press(Key.Escape);
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeTrue();
        this.Say("Ann waves");

        this.Frame();

        _scene.HudRenderer!.Toasts.Count.Should().Be(1);
        _scene.HudRenderer!.Toasts.DisplayText(0).Should().Be("Ann waves");
    }

    [Fact]
    public void ANoticeOnTheDeathScreen_ShowsAtOnce()
    {
        _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
        this.Frame();
        this.Say("Ann waves");

        this.Frame();

        _scene.HudRenderer!.Toasts.Count.Should().Be(1);
        _scene.HudRenderer!.Toasts.DisplayText(0).Should().Be("Ann waves");
    }

    [Fact]
    public void AWallBuiltWhileAMenuIsOpen_IsDrawnAtOnce()
    {
        using WorldGameplaySceneInputTests rig = new(gpu: true);
        rig.ABuiltWallIsBakedUnderTheMenu();
    }

    private void ABuiltWallIsBakedUnderTheMenu()
    {
        using SpriteBatch sprites = new(_gpu!);
        // Drawing reads more of the session than an update does.
        _session.Simulation.Returns(new WorldSimulation(tickRate: 30, _world.TileSize));
        _session.Races.Returns(new Abstractions.Configuration.Synced.SyncedRaceCatalog());
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Lightning.Returns(QuietFeatures.Instance);
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        this.Press(Key.Escape);

        // The hero's ground has arrived: a frame draws what is loaded and loads nothing itself.
        _ = _world.Chunks.GetOrCreate(
            Chunk2D.ToChunkCoord((int)MathF.Floor(_player.X / _world.TileSize)),
            Chunk2D.ToChunkCoord((int)MathF.Floor(_player.Y / _world.TileSize)));

        // The bakes around the view end first, so that only the news of the wall can ask for another.
        for (int frame = 0; frame < 300; frame++)
        {
            _scene.Render(_context, sprites, 1.0 / 60.0);
        }

        int baked = _scene.WorldRenderer!.Terrain!.Statistics.Count;
        _scene.Render(_context, sprites, 1.0 / 60.0);
        _scene.WorldRenderer!.Terrain!.Statistics.Count.Should().Be(baked, "the ground is still before the wall");
        this.Change((
            Chunk2D.ToChunkCoord((int)MathF.Floor(_player.X / _world.TileSize)),
            Chunk2D.ToChunkCoord((int)MathF.Floor(_player.Y / _world.TileSize))));

        this.Frame();
        _scene.Render(_context, sprites, 1.0 / 60.0);

        _scene.WorldRenderer!.Terrain!.Statistics.Count.Should().BeGreaterThan(baked);
    }

    // One changed chunk, told once, as a wall built in view is.
    private void Change((int ChunkX, int ChunkY) chunk)
    {
        bool told = false;
        _session.ChunkChanges.When(s => s.DrainDirtyChunks(Arg.Any<List<(int ChunkX, int ChunkY)>>())).Do(call =>
        {
            if (!told)
            {
                told = true;
                call.Arg<List<(int ChunkX, int ChunkY)>>().Add(chunk);
            }
        });
    }

    private void Say(string line)
    {
        bool said = false;
        _session.Events.When(s => s.DrainHudNotifications(Arg.Any<List<HudNotice>>())).Do(call =>
        {
            if (!said)
            {
                said = true;
                call.Arg<List<HudNotice>>().Add(new HudNotice(line, NoticeTone.Info));
            }
        });
    }
}
