// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Codex.Effects;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Tab and Shift-Tab reach every cell of the codex's scrolling walls, on the usual canvas and a smaller one (prompt 452).</summary>
public sealed class CodexWallKeyboardTests : IDisposable
{
    private static readonly StatusEffectCatalog s_shipped = StatusEffectLoader.ShippedDefaults();

    private readonly SubstituteWorldSession _world = new();
    private readonly HudState _state = new();
    private readonly HudOverlay _hud;

    public CodexWallKeyboardTests()
    {
        _world.Inner.Items.Returns(new SyncedItemCatalog());
        _world.Inner.Skills.Returns(new SyncedSkillCatalog());
        _world.Inner.StatusEffectDefinitions.Returns(s_shipped);
        _hud = new HudOverlay(
            _world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), _state);
        _state.IsVisible = true;
        _hud.Input.OpenCodexModal();
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    // A window of 720x405 is the one whose canvas is 960x540.
    [Theory]
    [InlineData(1280, 720, 1280, 720, false)]
    [InlineData(1280, 720, 1280, 720, true)]
    [InlineData(720, 405, 960, 540, false)]
    [InlineData(720, 405, 960, 540, true)]
    public void EveryCellOfBothWalls_IsReached(int width, int height, int canvasWidth, int canvasHeight, bool backwards)
    {
        CodexModalState state = _hud.CodexWindow.State;
        CodexModalLayout modal = CodexModalLayout.Compute(canvasWidth, canvasHeight);
        foreach (CodexModalTab tab in new[] { CodexModalTab.Effects, CodexModalTab.Places })
        {
            state.ActiveTab = tab;
            _hud.Input.ClearFocus();
            bool effects = tab == CodexModalTab.Effects;
            int total = effects ? s_shipped.Effects.Count : CodexPlaces.All.Length;
            CodexCellGrid Wall() => effects ? new CodexEffectsLayout(modal).Wall(state.EffectScroll) : new CodexPlacesLayout(modal).Wall(state.PlaceScroll);

            // The walk against the order starts where the wall ends.
            Wall().Fit(total);
            _ = (effects ? state.EffectScroll : state.PlaceScroll).MoveTo(backwards ? int.MaxValue : 0);

            HashSet<int> reached = [];
            for (int press = 0; press < (total * 2) + 20; press++)
            {
                _hud.Input.MoveFocus(_world.Death, backwards, width, height);
                RectangleF focused = _hud.Input.FocusedRect!.Value;
                if (Wall().TryHit(new Vector2(focused.X + (focused.Width * 0.5f), focused.Y + (focused.Height * 0.5f)), total, out int index)
                    && modal.LeftPane.Contains(new Vector2(focused.X, focused.Y)))
                {
                    _ = reached.Add(index);
                }
            }

            reached.Should().BeEquivalentTo(Enumerable.Range(0, total), tab.ToString());
        }
    }
}
