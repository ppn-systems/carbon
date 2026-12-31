// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>A screen of a list and a form, and a page the form may lead to, one of them at a time.</summary>
internal abstract class PagedMenuScene : MenuPageScene
{
    /// <summary>How far above the bottom of the canvas the band of its pages ends.</summary>
    internal const float PageBandInset = 124f;

    private IMenuPage? _shown;
    private IMenuPage? _form;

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

    /// <summary>Fills the page the form leads to and returns it; a screen whose form leads to none never steps there.</summary>
    protected virtual IMenuPage LoadDetail() => throw new NotSupportedException("This screen's form leads to no page.");

    /// <inheritdoc/>
    internal override void Take(SceneContext? context, MenuStep step)
    {
        if (step.Page == MenuPageChange.Form)
        {
            _form = this.LoadForm();
            _shown = _form;
        }
        else if (step.Page == MenuPageChange.List)
        {
            _shown = null;
        }
        else if (step.Page == MenuPageChange.Detail)
        {
            _shown = this.LoadDetail();
        }
        else if (step.Page == MenuPageChange.FormAgain)
        {
            _shown = _form;
        }

        base.Take(context, step);
    }
}
