// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Windowing.Input;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The world's input runs every frame, so a frame with nothing to say and a held attack allocate nothing.</summary>
public sealed class WorldInteractionInputAllocationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int Frames = 500;

    private static readonly Vector2 s_cursor = new(700f, 400f);

    private readonly HudOverlayRenderer _hud = new(Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(),
        new HudUiState());

    public void Dispose() => _hud.Dispose();

    [Fact]
    public void Frames_WithNoInput_AllocateNothing()
    {
        (RecordingWorldSession session, WorldInteractionInput input) = this.Create();

        AllocationResult result = AllocationProbe.Measure(Frames, Frames, _ => Frame(input, default));

        session.Strikes.Should().Be(0);
        result.Bytes.Should().Be(0);
    }

    [Fact]
    public void Frames_WithTheAttackHeld_AllocateNothing()
    {
        (RecordingWorldSession session, WorldInteractionInput input) = this.Create();
        Frame(input, new DesktopInputFrame { LeftClickPressed = true, LeftMouseDown = true, AttackPressed = true, AttackDown = true });
        DesktopInputFrame held = new() { LeftMouseDown = true, AttackDown = true };

        AllocationResult result = AllocationProbe.Measure(Frames, Frames, _ => Frame(input, in held));

        session.Strikes.Should().BeGreaterThan(Frames, "every held frame strikes again");
        result.Bytes.Should().Be(0);
    }

    [Theory]
    [InlineData(640f, 690f)]
    [InlineData(700f, 400f)]
    public void Frames_DecidingWhosePressItIs_AllocateNothing(float x, float y)
    {
        (RecordingWorldSession session, _) = this.Create();
        PointerOverHud pointer = new(session, _hud);
        PressOwners owners = new();
        KeyBindings keys = new();
        Vector2 at = new(x, y);
        MouseSnapshot mouse = new(at, at, Vector2.Zero, new bool[8], new bool[8]);
        pointer.PlaceOf(at, Width, Height).Should().Be(y > 600f ? PointerPlace.Slots : PointerPlace.Open);

        AllocationResult result = AllocationProbe.Measure(Frames, Frames, _ => owners.Decide(mouse, keys, pointer.PlaceOf(at, Width, Height)));

        result.Bytes.Should().Be(0);
    }

    private (RecordingWorldSession Session, WorldInteractionInput Input) Create()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        RecordingWorldSession session = new() { World = world };
        ManualClock clock = new();
        WorldInteractionInput input = new(session, _hud, new InventoryInputController(session), new InteractionController(session),
            new TradeInteraction(session, _hud, new DesktopOptions(), static (in _) => false, static () => false, static () => { }, clock),
            new InteractionWindows(session, _hud, static () => false, openBountyBoard: null));
        return (session, input);
    }

    private static void Frame(WorldInteractionInput input, in DesktopInputFrame frame)
    {
        input.Hear(in frame);
        input.Handle(in frame, s_cursor, Width, Height);
    }
}
