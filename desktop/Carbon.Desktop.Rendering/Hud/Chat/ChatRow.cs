// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Chat;

/// <summary>One drawn row of the chat log (ADR-058): a wrapped slice of a line, or the Accept/Decline buttons of an offer.</summary>
/// <param name="Line">The line the row belongs to.</param>
/// <param name="Display">The line's display text.</param>
/// <param name="Start">Start of the slice in <paramref name="Display"/>.</param>
/// <param name="Length">Length of the slice.</param>
/// <param name="NameStart">Start of the clickable sender name in <paramref name="Display"/>, or -1.</param>
/// <param name="NameLength">Length of the name.</param>
/// <param name="IsOfferButtons">Whether this row holds the Accept/Decline buttons instead of text.</param>
/// <param name="Color">Text colour.</param>
internal readonly record struct ChatRow(
    ChatLine Line,
    string Display,
    int Start,
    int Length,
    int NameStart,
    int NameLength,
    bool IsOfferButtons,
    ColorRgba Color)
{
    /// <summary>Gets whether the sender name lies (at least partly) in this row.</summary>
    public bool HasName => this.NameStart >= 0 && this.NameLength > 0 && this.NameStart < this.Start + this.Length && this.NameStart + this.NameLength > this.Start;
}
