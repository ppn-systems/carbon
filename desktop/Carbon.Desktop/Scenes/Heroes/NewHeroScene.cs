// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Profile;
using Carbon.Graphics.Scenes.Director;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>The screen that asks another hero's name and look (ADR-204 D2), over the hero choosing page.</summary>
internal sealed class NewHeroScene : MenuPageScene
{
    private readonly ProfilePage _page;

    /// <summary>Initializes a new instance of the <see cref="NewHeroScene"/> class.</summary>
    /// <param name="flow">Shared menu coordinator.</param>
    /// <param name="refused">The hero the world would not make, with the reason; <see langword="null"/> for a first try.</param>
    public NewHeroScene(MenuFlow flow, NewHeroRequest? refused = null)
        : base(nameof(NewHeroScene), flow, "new_hero")
    {
        ArgumentNullException.ThrowIfNull(flow);
        NewHeroRequest? asked = null;
        HeroForm form = new(
            "heroes.new_header",
            "heroes.create",
            refused?.Name ?? string.Empty,
            refused?.Look ?? flow.Files.Heroes.Profile.Look,
            (name, look) =>
            {
                asked = new NewHeroRequest(name, look);
                return true;
            })
        {
            Refusal = refused?.Refusal,
            Next = () => new HeroChoiceScene(this.Flow, asked),
        };
        _page = new ProfilePage(
            form,
            flow.Session.Races.Current ?? RaceCatalog.LoadShippedDefaults(),
            flow.Mods.VectorArt,
            flow.Options.View.MenuMotion,
            flow.Audio,
            () => new HeroChoiceScene(this.Flow));
    }

    /// <inheritdoc/>
    internal override ProfilePage Page => _page;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _page.Open();
    }
}
