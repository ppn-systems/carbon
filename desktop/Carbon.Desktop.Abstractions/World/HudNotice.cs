// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>A localized HUD notice with the tone its toast shows in.</summary>
/// <param name="Text">The localized line.</param>
/// <param name="Tone">How the toast reads.</param>
public readonly record struct HudNotice(string Text, NoticeTone Tone)
{
    /// <summary>A neutral notice.</summary>
    public static HudNotice Info(string text) => new(text, NoticeTone.Info);

    /// <summary>A notice that something good happened.</summary>
    public static HudNotice Success(string text) => new(text, NoticeTone.Success);

    /// <summary>A notice that an action could not be done or needs attention.</summary>
    public static HudNotice Warning(string text) => new(text, NoticeTone.Warning);

    /// <summary>A notice that something was lost or broke.</summary>
    public static HudNotice Error(string text) => new(text, NoticeTone.Error);
}
