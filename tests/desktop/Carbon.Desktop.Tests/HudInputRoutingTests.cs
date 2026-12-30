// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Hud.Windows;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Items.Containers;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterization of the HUD's input guards, pinned before the hit-tests moved off the renderer: each hit-test answers
/// only while the HUD is visible, the HUD-level ones go quiet while a modal is open, and the modal ones answer only while
/// their window (and tab) is open.
/// </summary>
public sealed class HudInputRoutingTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public HudInputRoutingTests()
    {
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _hud.Settings.Display.ShowMinimap = true;
    }

    public void Dispose() => _hud.Dispose();

    [Fact]
    public void TryHitTestHotbar_HiddenHud_HitsNothing()
    {
        List<Vector2> hits = Hits(p => _hud.Elements.Hotbar.TryHitTestHotbar(p, Width, Height, out _));
        hits.Should().NotBeEmpty("the hotbar is on screen");

        _state.IsVisible = false;
        hits.FindAll(p => _hud.Elements.Hotbar.TryHitTestHotbar(p, Width, Height, out _)).Should().BeEmpty();
    }

    [Fact]
    public void TryHitTestHotbar_SlotsAreDistinctAndOrderedLeftToRight()
    {
        List<byte> slots = new();
        foreach (Vector2 p in Grid())
        {
            if (_hud.Elements.Hotbar.TryHitTestHotbar(p, Width, Height, out byte slot) && !slots.Contains(slot))
            {
                slots.Add(slot);
            }
        }

        slots.Should().HaveCount(9).And.BeInAscendingOrder("the grid walks each row left to right");
    }

    [Fact]
    public void TryHitTestMinimap_ModalOpenOrHidden_HitsNothing()
    {
        List<Vector2> hits = Hits(p => _hud.Elements.Minimap.TryHitTestMinimap(p, Width));
        hits.Should().NotBeEmpty("the minimap is on screen");

        _hud.State.Windows.Open(_hud.ForgeWindow);
        hits.FindAll(p => _hud.Elements.Minimap.TryHitTestMinimap(p, Width)).Should().BeEmpty("a modal covers the HUD");
        _hud.State.Windows.Close(_hud.ForgeWindow);
        _state.IsVisible = false;
        hits.FindAll(p => _hud.Elements.Minimap.TryHitTestMinimap(p, Width)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlayerModalTab.Inventory, true, true)]
    [InlineData(PlayerModalTab.Character, true, false)]
    [InlineData(PlayerModalTab.Inventory, false, false)]
    public async Task BagPress_PicksUpOnlyOnTheBagPageOfAShownHud(PlayerModalTab page, bool shown, bool picks)
    {
        RecordingWorldSession session = new();
        await using ConfiguredAsyncDisposable scope = session.ConfigureAwait(true);
        session[0] = new ItemSlot(session.Items.Rules.ItemCatalog.All[0].Id, 1);
        _hud.State.Windows.Open(_hud.PlayerWindow);
        _hud.PlayerWindow.ActiveTab = page;
        _state.IsVisible = shown;
        HudWindowInput press = new(_hud.InventoryTab.SlotCenter(0, Width, Height), Width, Height, LeftPressed: true, LeftHeld: true);

        _hud.Input.DeliverInput(session, in press);

        _hud.InventoryTab.CarriedSlot.Should().Be(picks ? 0 : -1);
    }

    [Fact]
    public void ForgeClick_OutsideTheOpenForge_ClosesIt()
    {
        _hud.State.Windows.Open(_hud.ForgeWindow);
        HudWindowInput press = new(new Vector2(2f, 2f), Width, Height, LeftPressed: true);

        _hud.Input.DeliverInput(QuietWorld.For<IWorldSession>(), in press);

        _hud.ForgeWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void ModalHitTests_HiddenHud_HitNothing()
    {
        _hud.State.Windows.Open(_hud.ForgeWindow);
        List<Vector2> close = Hits(p => _hud.ForgeWindow.HitCloseButton(p, Width, Height));
        List<Vector2> inside = Hits(p => _hud.Input.IsPointInActiveModal(p, Width, Height));
        close.Should().NotBeEmpty();
        inside.Should().NotBeEmpty();

        _state.IsVisible = false;
        HudWindowInput press = new(close[0], Width, Height, LeftPressed: true);
        _hud.Input.DeliverInput(QuietWorld.For<IWorldSession>(), in press).Should().BeFalse("a hidden HUD gives the press to no window");
        _hud.ForgeWindow.IsOpen.Should().BeTrue();
        inside.FindAll(p => _hud.Input.IsPointInActiveModal(p, Width, Height)).Should().BeEmpty();
    }

    [Fact]
    public async Task BagPress_AtDoubleWindowSize_MapsWindowPixelsOntoTheCanvas()
    {
        RecordingWorldSession session = new();
        await using ConfiguredAsyncDisposable scope = session.ConfigureAwait(true);
        session[7] = new ItemSlot(session.Items.Rules.ItemCatalog.All[0].Id, 1);
        _hud.State.Windows.Open(_hud.PlayerWindow);
        Vector2 centre = _hud.InventoryTab.SlotCenter(7, Width, Height);
        HudWindowInput press = new(centre * 2f, Width * 2, Height * 2, LeftPressed: true, LeftHeld: true);

        _hud.Input.DeliverInput(session, in press);

        _hud.InventoryTab.CarriedSlot.Should().Be(7);
    }

    private static List<Vector2> Hits(Func<Vector2, bool> hitTest)
    {
        List<Vector2> hits = new();
        foreach (Vector2 p in Grid())
        {
            if (hitTest(p))
            {
                hits.Add(p);
            }
        }

        return hits;
    }

    private static IEnumerable<Vector2> Grid()
    {
        for (float y = 3f; y < Height; y += 6f)
        {
            for (float x = 3f; x < Width; x += 6f)
            {
                yield return new Vector2(x, y);
            }
        }
    }
}
