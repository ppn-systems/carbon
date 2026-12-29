// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer;

/// <summary>Execution modes supported by the Carbon installer binary.</summary>
public enum CommandMode
{
    /// <summary>Interactive setup wizard or silent web install.</summary>
    Install = 0,

    /// <summary>Applies a pre-downloaded staged update archive.</summary>
    ApplyStaged = 1,

    /// <summary>Dedicated uninstaller flow.</summary>
    Uninstall = 2,
}
