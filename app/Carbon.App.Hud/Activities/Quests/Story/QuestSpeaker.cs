// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>Who stands beside the words: their portrait and their name, by archetype.</summary>
internal sealed class QuestSpeaker
{
    private readonly SpeakerHead _head = new();
    private readonly CachedLabel<(int Archetype, int Version)> _name = new();

    /// <summary>Gets the name of <paramref name="archetype"/>.</summary>
    public string Name(int archetype) => _name.Get(
        (archetype, GameText.Current.Version),
        static k => GameText.Get(EntityNameKeys.NpcKey(NpcCatalog.Embedded.GetSpec((ushort)k.Archetype).Name)));

    public static void DrawSkin(in WindowFrame f, in RectangleF portrait) => f.Skin.DrawFill(f.SpriteBatch, in portrait, UiPalette.GlassCell);

    public void DrawGeometry(in WindowFrame f, int archetype, in RectangleF portrait)
    {
        if (archetype == 0 || f.Art is not { } art || !art.TryGetNpc((ushort)archetype, out CompiledVectorRig? rig))
        {
            return;
        }

        InterfaceArt.Portrait(f.Geometry, _head.Of(rig), portrait.Center + new Vector2(0f, 2f), QuestWindowLayout.PortraitSide, art, f.AnimTime);
    }
}
