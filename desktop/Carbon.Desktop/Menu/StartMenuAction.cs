// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Menu;

/// <summary>A button on the start screen.</summary>
internal enum StartMenuAction
{
    /// <summary>Sign in with the remembered account and go to character select.</summary>
    Continue,

    /// <summary>Forget the remembered account.</summary>
    LogOut,

    /// <summary>Open the login screen.</summary>
    Login,

    /// <summary>Open the register screen.</summary>
    Register,

    /// <summary>Open the server screen.</summary>
    Server,

    /// <summary>Close the game (the small button under the others).</summary>
    Quit,
}
