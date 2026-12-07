// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>What Enter does on a form.</summary>
internal enum FormEnterOutcome
{
    /// <summary>Focus moved to the next empty field instead of sending.</summary>
    MovedFocus,

    /// <summary>The form should be sent.</summary>
    Submit,
}
