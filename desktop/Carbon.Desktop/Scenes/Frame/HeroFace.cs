// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Races;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Menu;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The face of the one hero of this player, as the menus show it.</summary>
internal sealed class HeroFace(PlayerFiles files, EffectiveModAssets mods, Func<RaceCatalog> races)
{
    private readonly SpeakerHead _head = new();

    /// <summary>Gets the hero whose face this is.</summary>
    public HeroProfile Hero => files.Heroes.Profile;

    /// <summary>
    /// Draws the face within <paramref name="side"/> units around <paramref name="center"/>. Returns whether there was
    /// art to draw it with. The head stands still: at this size a nod pulls an ear off the face.
    /// </summary>
    public bool Draw(GeometryBatch geometry, Vector2 center, float side)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        // The backdrop compiles the art on a worker; the title never waits for it.
        if (!mods.VectorArt.IsReady || mods.VectorArt.Value is not { } art)
        {
            return false;
        }

        if (!CharacterLookResolver.TryResolve(art, races(), this.Hero.Look, out CompiledVectorRig? rig, out CharacterPalette palette) || rig is null)
        {
            return false;
        }

        InterfaceArt.Portrait(geometry, _head.Of(rig), center, side, art, palette: palette);
        return true;
    }
}
