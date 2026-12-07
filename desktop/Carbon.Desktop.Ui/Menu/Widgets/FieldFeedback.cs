// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>The kind of line shown under a field.</summary>
internal enum FieldFeedback
{
    /// <summary>Nothing under the field.</summary>
    None,

    /// <summary>A problem to fix: red text, a "!" badge and a red border.</summary>
    Error,

    /// <summary>Correct: a green check inside the field; the message (if any) is green.</summary>
    Success,

    /// <summary>A neutral note (e.g. the password strength word).</summary>
    Hint,
}
