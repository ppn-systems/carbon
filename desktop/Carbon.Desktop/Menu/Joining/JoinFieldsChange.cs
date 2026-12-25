// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Joining;

/// <summary>
/// What the typed fields have to be made to hold after a step: whether the passwords are emptied and hidden again, and
/// the name the name field shows, or <see langword="null"/> to leave it.
/// </summary>
internal readonly record struct JoinFieldsChange(bool ClearSecrets, string? Name);
