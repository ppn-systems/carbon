// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Codex &amp; Cosmetic Wardrobe window (ADR-079).</summary>
public sealed class CodexWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly CodexModalWidget _widget = new();

    internal CodexWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Codex;

    internal override int FocusPage => (int)_surface.State.Codex.ActiveTab;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.Art, _surface.State.Codex, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CodexModalLayout.HitClose(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => CodexModalLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        if (!_widget.HandleClick(p.Mouse, _surface.State.Codex, p.World, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowCodexModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Closes every window and opens the Codex (ADR-079).</summary>
    public void Open()
    {
        _surface.State.CloseAllModals();
        _surface.State.Codex.ResetScrolls();
        _surface.State.ShowCodexModal = true;
    }

    /// <summary>Handles mouse-wheel scrolling inside the Codex &amp; Cosmetic Wardrobe modal.</summary>
    public bool HandleCodexScroll(IWorldReadModel world, int delta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_surface.State.IsVisible || !_surface.State.ShowCodexModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _widget.HandleScroll(delta, mousePos, _surface.State.Codex, world, viewportWidth, viewportHeight);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(width, height);
        targets.Add(layout.TabBestiary);
        targets.Add(layout.TabBiomes);
        targets.Add(layout.TabCompendium);
        targets.Add(layout.TabAchievements);
        switch (_surface.State.Codex.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows; i++)
                {
                    targets.Add(layout.GetBestiaryRowRect(i));
                }

                break;
            case CodexModalTab.Compendium:
                for (int i = 0; i < CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows; i++)
                {
                    targets.Add(layout.GetCompendiumCellRect(i));
                }

                break;
            case CodexModalTab.Achievements:
                for (int i = 0; i < CodexAchievementsPage.Groups; i++)
                {
                    targets.Add(layout.GetAchievementGroupRect(i));
                }

                for (int i = 0; i < CodexAchievementsPage.VisibleRows; i++)
                {
                    targets.Add(layout.GetUseTitleRect(i));
                }

                targets.Add(layout.GetNoTitleRect());
                break;
            case CodexModalTab.Biomes:
            default:
                break;
        }

        targets.Add(layout.CloseButton);
    }
}
