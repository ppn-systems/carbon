// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>Active step of the direct in-world multiplayer join and profile-auth flow (ADR-075).</summary>
internal enum ServerJoinMode
{
    Connecting = 0,
    Register = 1,
    Login = 2,
    ChangeName = 3,
    EnteringWorld = 4,
    Error = 5,
}
