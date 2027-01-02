// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Hud.Minimap;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The radar takes the daylight of the hour only where a sky is seen (prompt 495).</summary>
public sealed class MinimapDaylightSkyTests : IDisposable
{
    private const int Width = 1280;
    private const float Midnight = 0f;
    private const float Noon = 12f;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin;
    private readonly GeometryCapture _geometry = new();
    private readonly MinimapRadarWidget _radar;

    public MinimapDaylightSkyTests()
    {
        _sprites = new SpriteBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _radar = new MinimapRadarWidget(_device);
    }

    public void Dispose()
    {
        _radar.Dispose();
        _geometry.Dispose();
        _skin.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Draw_InAMine_ShowsTheSameMapAtMidnightAsAtNoon()
    {
        StillWorld mine = new(generator: new CavernWorldGenerator(new ProceduralWorldGenerator(1337UL))) { WorldKind = WorldKind.Dungeon };

        (List<uint> nightTints, List<(float, float, uint)> nightMarks) = this.Draw(mine, Midnight, default);
        (List<uint> dayTints, List<(float, float, uint)> dayMarks) = this.Draw(mine, Noon, default);

        nightTints.Should().NotBeEmpty().And.OnlyContain(tint => tint == ColorRgba.White.PackedValue);
        nightTints.Should().Equal(dayTints);
        nightMarks.Should().Equal(dayMarks);
    }

    [Fact]
    public void Draw_UnderTheSky_DarkensAtNight()
    {
        StillWorld land = new();

        (List<uint> nightTints, List<(float, float, uint)> nightMarks) = this.Draw(land, Midnight, default);
        (List<uint> dayTints, List<(float, float, uint)> dayMarks) = this.Draw(land, Noon, default);

        nightTints.Should().NotBeEmpty().And.OnlyContain(tint => tint == MinimapDaylight.Tint(Midnight).PackedValue);
        dayTints.Should().NotBeEmpty().And.OnlyContain(tint => tint == ColorRgba.White.PackedValue);
        nightMarks.Should().Contain(mark => mark.Item3 == MinimapDaylight.Wash(Midnight).PackedValue);
        dayMarks.Count.Should().BeLessThan(nightMarks.Count, "no wash is laid by day");
    }

    [Fact]
    public void Draw_UnderTheGround_KeepsTheColdTintAndNoWash()
    {
        StillWorld deep = new(generator: new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL))) { WorldKind = WorldKind.Dungeon };
        UnderworldMood mood = new(1f, 0f, stillMotion: true);

        (List<uint> nightTints, List<(float, float, uint)> nightMarks) = this.Draw(deep, Midnight, mood);
        (List<uint> dayTints, List<(float, float, uint)> dayMarks) = this.Draw(deep, Noon, mood);

        uint cold = new ColorRgba(176, 188, 214, 255).PackedValue;
        nightTints.Should().NotBeEmpty().And.OnlyContain(tint => tint == cold);
        nightTints.Should().Equal(dayTints);
        nightMarks.Should().Equal(dayMarks);
        nightMarks.Should().NotContain(mark => mark.Item3 == MinimapDaylight.Wash(Midnight).PackedValue);
    }

    // The tint of every piece of land drawn, and every vertex of the shapes over it.
    private (List<uint> Tints, List<(float, float, uint)> Marks) Draw(StillWorld world, float hour, UnderworldMood mood)
    {
        world.TimeHour = hour;
        _skin.Mood = mood;

        // A few chunks are baked a frame: draw until all the land in view is there.
        for (int frame = 0; frame < 16; frame++)
        {
            _sprites.Begin();
            _radar.DrawSkin(_sprites, _skin, world, art: null, Width);
            _sprites.End();
        }

        _sprites.Begin();
        _radar.DrawSkin(_sprites, _skin, world, art: null, Width);
        List<uint> tints =
        [
            .. BatchContents.Sprites(_sprites)
                .Where(sprite => sprite.Texture.Width == MinimapTerrainCache.AtlasSize)
                .Select(sprite => sprite.Color),
        ];
        _sprites.End();

        IReadOnlyList<VertexColor> shapes = _geometry.Draw(batch => _radar.DrawGeometry(
            batch, world, world, world.Pose, world.Quests, lockedTargetNetworkId: 0UL, art: null, Width, mood: mood));
        return (tints, [.. shapes.Select(vertex => (vertex.Position.X, vertex.Position.Y, vertex.Color))]);
    }
}
