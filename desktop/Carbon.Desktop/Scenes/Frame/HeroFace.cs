// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Menu;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The face of the one hero of this player, as the menus show it.</summary>
internal sealed class HeroFace(MenuFlow flow)
{
    private readonly SpeakerHead _head = new();
    private RaceCatalog? _shipped;

    /// <summary>Gets the hero whose face this is.</summary>
    public HeroProfile Hero => flow.Files.Heroes.Profile;

    /// <summary>
    /// Draws the face within <paramref name="side"/> units around <paramref name="center"/>. Returns whether there was
    /// art to draw it with.
    /// </summary>
    public bool Draw(GeometryBatch geometry, Vector2 center, float side, float time)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        // The backdrop compiles the art on a worker; the title never waits for it.
        if (!flow.Mods.VectorArt.IsReady || flow.Mods.VectorArt.Value is not { } art)
        {
            return false;
        }

        // No server has sent its catalog before the first join, so the shipped one says what the look is.
        RaceCatalog races = flow.Session.Races?.Current ?? (_shipped ??= RaceCatalog.LoadShippedDefaults());
        if (!CharacterLookResolver.TryResolve(art, races, this.Hero.Look, out CompiledVectorRig? rig, out CharacterPalette palette) || rig is null)
        {
            return false;
        }

        InterfaceArt.Portrait(geometry, _head.Of(rig), center, side, art, time, palette: palette);
        return true;
    }
}
