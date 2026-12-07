// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Audio;

/// <summary>Interface sounds raised by widgets (hover enter, click).</summary>
public interface IUiSoundSink
{
    /// <summary>The pointer started hovering an interactive control.</summary>
    void Hover();

    /// <summary>A control was clicked.</summary>
    void Click();
}
