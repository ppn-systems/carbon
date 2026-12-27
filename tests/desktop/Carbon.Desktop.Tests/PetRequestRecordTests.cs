// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What every click of the pet window asks of the server, taken before the window was redrawn (prompt 334).</summary>
[Collection("GameText")]
public sealed class PetRequestRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly IPetSession _pets = Substitute.For<IPetSession>();
    private readonly HudOverlayRenderer _hud;

    public PetRequestRecordTests()
    {
        PetSlotView pet = new(101, PetTrait.Fetch, 1, 0U, 40U, 60, 100, null);
        _pets.View.Returns(new PetView(1U, PetResult.None, PetPresence.Following, 0, 7UL, null, [pet, pet]));
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.Pets.Returns(_pets);
        _hud = new HudOverlayRenderer(
            Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState(),
            time: _clock);
        _session.Inventory[0] = new ItemSlot(4U, 3);
        this.Window.Open(_session);
    }

    private PetsWindow Window => _hud.PetsWindow;

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TheWindow_AsksWhatItAsked()
    {
        this.Click(PetWindowLayout.Button(Width, Height, 0)).Should().Be("Dismiss 0");
        this.Click(PetWindowLayout.Button(Width, Height, 1)).Should().Be("Feed 0");
        this.Click(PetWindowLayout.Row(Width, Height, 1)).Should().BeEmpty();
        this.Click(PetWindowLayout.Button(Width, Height, 0)).Should().Be("Summon 1");
        this.Click(PetWindowLayout.Button(Width, Height, 2)).Should().BeEmpty("the first press asks");
    }

    private string Click(RectangleF drawn)
    {
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        _pets.ClearReceivedCalls();
        _ = this.Window.HandlePointer(_session, new HudWindowInput(drawn.Center, Width, Height, LeftPressed: true));
        return string.Join(
            ";",
            _pets.ReceivedCalls().Where(static c => c.GetMethodInfo().Name == nameof(IPetSession.TrySend))
                .Select(static c => $"{c.GetArguments()[0]} {c.GetArguments()[1]}"));
    }
}
