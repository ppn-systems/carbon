// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>How strong a new password looks; shown as a four-step meter under the register password field.</summary>
internal enum PasswordStrengthLevel
{
    /// <summary>Shorter than the server allows.</summary>
    TooShort,
    Weak,
    Fair,
    Good,
    Strong,
}
