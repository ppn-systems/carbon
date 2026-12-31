// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A steady HUD frame with the duel's banner and three invitation cards costs no bytes.</summary>
[Collection("GameText")]
public sealed class DuelHudTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;

    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void Update_AHiddenHud_StillStampsTheFrameTheGroundCountsBy()
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>());
        hud.State.IsVisible = false;
        hud.State.FrameTime = default;

        hud.Stepper.Update(new StillWorld(), Width, Height, Step);

        hud.State.FrameTime.Should().NotBe(default);
    }

    [Fact]
    public void Update_ADuelBannerOnScreen_MakesAnAchievementWait()
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty), VectorArtLibrary.LoadOrDefault());
        DateTimeOffset later = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
        hud.State.Duel = new DuelView(DuelPhase.Fighting, true, 7UL, "Ann", Vector2.Zero, 384f, default, later, null);
        hud.Stepper.Update(world, Width, Height, Step);
        hud.Elements.Achievement.Show("first_duel", hold: true);
        hud.Stepper.Update(world, Width, Height, Step);

        hud.Surface.TopStack.Duel.Should().BeGreaterThan(0f);
        hud.Elements.Achievement.GetVisibleBottom(world).Should().Be(0f, "the banner and its ending have the top of the screen");

        hud.State.Duel = null;
        for (int frame = 0; frame < 30; frame++)
        {
            hud.Stepper.Update(world, Width, Height, Step);
        }

        hud.State.DuelBoard.IsShown.Should().BeFalse();
        hud.Elements.Achievement.GetVisibleBottom(world).Should().BeGreaterThan(0f);
    }

    [Fact]
    public void UpdateAndRender_BannerAndThreeCards_AllocateNothing()
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        // The HUD asks the anvil of the session it was built over every frame, and a substitute allocates when asked.
        IWorldSession session = QuietWorld.Session();
        session.Forge.Returns(QuietFeatures.Instance);
        using HudOverlayRenderer hud = new(session, device, new HudStores(string.Empty), VectorArtLibrary.LoadOrDefault());
        // The renderer stamps its frames with the real clock, so what must not run out ends far ahead of any run.
        DateTimeOffset now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset later = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
        hud.State.Duel = new DuelView(DuelPhase.Fighting, true, 7UL, "Ann", Vector2.Zero, 384f, now, later, null);
        hud.State.TradeInvites =
        [
            new PlayerTradeInviteView(1UL, "Bo", now, later),
            new PlayerTradeInviteView(2UL, "A_name_far_too_long_for_one_card_to_hold", now, later),
            new PlayerTradeInviteView(3UL, "Cy", now, later),
        ];

        void Frame()
        {
            hud.Stepper.Update(world, Width, Height, Step);
            hud.Painter.Render(world, sprites, Width, Height, Step);
        }

        for (int frame = 0; frame < 240; frame++)
        {
            Frame();
        }

        hud.State.Invitations.Count.Should().Be(InvitationStack.Capacity);
        hud.State.DuelBoard.IsShown.Should().BeTrue();

        // The clock writes a new text when its second turns, so the quietest of three runs is what every frame costs.
        AllocationResult? quietest = null;
        for (int run = 0; run < 3; run++)
        {
            AllocationWindow window = AllocationProbe.Start();
            for (int frame = 0; frame < 30; frame++)
            {
                Frame();
            }

            quietest = AllocationProbe.Quieter(quietest, window.Stop(30));
        }

        quietest!.Value.Bytes.Should().Be(0L, quietest.Value.ToString());
    }
}
