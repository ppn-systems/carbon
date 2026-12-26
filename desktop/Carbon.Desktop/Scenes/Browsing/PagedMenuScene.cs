// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Menu;
using Carbon.Graphics.Scenes.Director;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>A screen of two pages, a list and a form, one of them at a time.</summary>
internal abstract class PagedMenuScene : MenuPageScene
{
    /// <summary>How far above the bottom of the canvas the band of its pages ends.</summary>
    internal const float PageBandInset = 124f;

    private IMenuPage? _shown;

    protected PagedMenuScene(string name, MenuFlow flow, string captureName)
        : base(name, flow, captureName)
    {
    }

    /// <summary>Gets the page that shows; the list until a step leads to the form.</summary>
    internal override IMenuPage Page => _shown ?? this.ListPage;

    /// <summary>Gets the page the screen opens on.</summary>
    protected abstract IMenuPage ListPage { get; }

    /// <summary>Fills the form with what it is for and returns it.</summary>
    protected abstract IMenuPage LoadForm();

    /// <inheritdoc/>
    internal override void Take(SceneContext? context, MenuStep step)
    {
        if (step.Page == MenuPageChange.Form)
        {
            _shown = this.LoadForm();
        }
        else if (step.Page == MenuPageChange.List)
        {
            _shown = null;
        }

        base.Take(context, step);
    }
}
