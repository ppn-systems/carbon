// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>What the Account page asks the server for (ADR-127).</summary>
/// <param name="CurrentPassword">The password of the account.</param>
/// <param name="NewPassword">The new password, or empty to only sign out other devices.</param>
public readonly record struct SettingsAccountRequest(string CurrentPassword, string NewPassword)
{
    /// <summary>Leaves the passwords out of anything that prints the value.</summary>
    public override string ToString() => nameof(SettingsAccountRequest);
}
