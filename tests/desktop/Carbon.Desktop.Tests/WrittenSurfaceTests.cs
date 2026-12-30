// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the windows themselves write: a large number is cut, never rounded up, and a place has no marks (ADR-141).</summary>
[Collection(GameTextGroup.Name)]
public sealed class WrittenSurfaceTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const ulong Large = 1_999_999UL;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();

    public WrittenSurfaceTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);

        SyncedSkillCatalog skills = new();
        SyncedProgressionConfig progression = new();
        _ = progression.Apply(ShippedConfig.Catalog("progression"));
        _world.Skills.Returns(skills);
        _world.Progression.Returns(progression);
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData("en", "SM 1,999,999")]
    [InlineData("vi", "SM 1.999.999")]
    public void PlayerFrame_WritesThePowerWholeWhileItFits(string language, string expected)
    {
        _ = Speak(language);
        _world.LocalPlayerPower.Returns(Large);
        PlayerFrameWidget frame = new();

        frame.Step(_world, 0.016f);

        frame.PowerLine(_font, "Aria").Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "1.9M Diamond")]
    [InlineData("vi", "1,9M kim cương")]
    public void SkillWindow_CutsItsDiamonds(string language, string expected)
    {
        RecordingLocalizer written = Speak(language);
        _world.LocalPlayerDiamonds.Returns((long)Large);
        SkillMasterModalWidget window = new();
        HudWindowFrame frame = new(
            _world, null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, default, 0f, 1f);

        SkillMomentStyle style = default;
        window.Render(in frame, pointerDown: false, in style);

        written.Written.Should().Contain(expected);
    }

    // A contract pays 3,800 gold at most, so the card is driven where its own numbers round: 1,999.
    [Theory]
    [InlineData("en", "1.4K-1.9K")]
    [InlineData("vi", "1,4K-1,9K")]
    public void BountyCard_CutsItsReward(string language, string expected)
    {
        RecordingLocalizer written = Speak(language);
        BountyContractView contract = new(6, BountyObjectiveKind.KillBossOrElite, BountySlotState.Available, 0, 1, 0, 1_999, 0, 0, 0, 0);
        _world.Bounties.Board.Returns(new BountyBoardView(1, [contract]));
        BountyBoardModalWidget board = new();

        HudWindowFrame frame = new(
            _world, null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, default, 0f, 1f);
        BountyBoardView view = _world.Bounties.Board;
        BountyPage page = BountyPage.Of(in view, new BountyChoice(), new BountyHandIn());

        board.Render(in frame, in page, default, paidSince: 0f, pointerDown: false);

        written.Written.Should().Contain(expected);
    }

    [Fact]
    public void WorldMapReadout_LeavesTheCoordinatesAsTheyAre()
    {
        _ = Speak("vi");
        IWorldTerrainView terrain = Substitute.For<IWorldTerrainView>();
        terrain.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32f));

        string readout = new WorldMapStatusPainter().Readout(terrain, new ExploredMap(string.Empty).Chunks, (1500f, -3400f), out _);

        readout.Should().Contain("(1500, -3400)");
    }

    [Fact]
    public void WorldBossCard_LeavesTheCoordinatesAsTheyAre()
    {
        RecordingLocalizer written = Speak("vi");
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        WorldBossView boss = new(
            WorldBossPhase.Announced, "world_boss.title", new Vector2(1500f * 32f, 2400f * 32f), now.AddMinutes(3), 1000, 0, 0, 0, false, 0L, 0, 0);
        WorldBossWidget widget = new();

        _sprites.Begin();
        widget.DrawText(_sprites, _font, in boss, now, 32f, Width, 100f);
        _sprites.End();

        written.Written.Should().Contain(line => line.Contains("(1500, 2400)"));
    }

    private static RecordingLocalizer Speak(string language)
    {
        Localizer localizer = EnglishText.Create();
        localizer.SetLanguage(language).Should().BeTrue();
        RecordingLocalizer recording = new(localizer);
        GameText.Current = recording;
        return recording;
    }
}
