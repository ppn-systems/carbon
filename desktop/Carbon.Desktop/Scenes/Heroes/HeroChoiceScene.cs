// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Graphics.Scenes.Director;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>
/// The screen on which the owner of a local world chooses which hero to play (ADR-204 D2), before the world is entered
/// and after leaving a hero in it.
/// </summary>
internal sealed class HeroChoiceScene : MenuPageScene
{
    private readonly HeroChoicePage _page;

    /// <summary>Initializes a new instance of the <see cref="HeroChoiceScene"/> class.</summary>
    /// <param name="flow">Shared menu coordinator.</param>
    /// <param name="asked">A hero to make and enter as at once; <see langword="null"/> to choose.</param>
    /// <param name="listed">The heroes to show instead of asking the world for them (screenshot samples).</param>
    public HeroChoiceScene(MenuFlow flow, NewHeroRequest? asked = null, IReadOnlyList<CharacterRosterEntry>? listed = null)
        : base(nameof(HeroChoiceScene), flow, "heroes")
    {
        ArgumentNullException.ThrowIfNull(flow);
        _page = new HeroChoicePage(flow, asked, listed);
    }

    /// <inheritdoc/>
    internal override HeroChoicePage Page => _page;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _page.Open();
    }

    /// <inheritdoc/>
    internal override void Take(SceneContext? context, MenuStep step)
    {
        this.EnteringWorld = _page.IsEnteringWorld;
        base.Take(context, step);
    }
}
