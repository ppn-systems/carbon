// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>
/// Which picture belongs beside the seed field: it follows the text, waits for the typing to rest, and holds the picture
/// before until the new one is there.
/// </summary>
internal sealed class LandPreview(LandPictureWorker worker)
{
    /// <summary>Seconds without a change before a picture is begun.</summary>
    internal const float RestSeconds = 0.2f;

    private string? _text;
    private float _waiting;
    private bool _due;

    /// <summary>Gets the picture to show, which may be the one of an earlier seed; <see langword="null"/> for none.</summary>
    public LandPicture? Picture { get; private set; }

    /// <summary>Gets whether the field is empty, which means a seed drawn when the world is made.</summary>
    public bool IsAnyLand { get; private set; }

    /// <summary>Gets whether <see cref="Picture"/> is not the one of the text yet.</summary>
    public bool IsBehind { get; private set; }

    /// <summary>Gets the drawing in hand, for tests.</summary>
    internal Task Running => worker.Running;

    /// <summary>Takes the field's text for one frame of <paramref name="dt"/> seconds.</summary>
    public void Follow(string text, float dt)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!string.Equals(text, _text, StringComparison.Ordinal))
        {
            this.Change(text);
        }
        else if (_due)
        {
            _waiting += dt;
        }

        // Taken before a request is made, so an answer never shows in the frame that asked, however quick the worker is.
        if (worker.TryTake(out LandPicture? picture))
        {
            this.Picture = picture;
            this.IsBehind = false;
        }

        if (_due && _waiting >= RestSeconds)
        {
            _due = false;
            worker.Request(WorldSeed.Resolve(text));
        }
    }

    /// <summary>Forgets the text and the picture, and gives up any work.</summary>
    public void Close()
    {
        worker.Cancel();
        _text = null;
        _due = false;
        this.Picture = null;
        this.IsBehind = false;
        this.IsAnyLand = false;
    }

    private void Change(string text)
    {
        // The first text of a page need not rest: nobody is typing.
        _waiting = _text is null ? RestSeconds : 0f;
        _text = text;
        worker.Cancel();
        this.IsAnyLand = string.IsNullOrWhiteSpace(text);
        _due = !this.IsAnyLand;
        this.IsBehind = _due;
        if (this.IsAnyLand)
        {
            this.Picture = null;
        }
    }
}
