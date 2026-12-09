// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Hit-test outcome returned by <see cref="ChatAutocompleteController.TryHandleClick"/> (ADR-065).
/// </summary>
internal enum AutocompleteHitKind : byte
{
    /// <summary>Click landed outside the autocomplete popup.</summary>
    Miss = 0,

    /// <summary>Click landed inside popup chrome without selecting a suggestion row.</summary>
    Consumed = 1,

    /// <summary>Click selected a suggestion row and applied it to the chat input.</summary>
    Applied = 2,
}
