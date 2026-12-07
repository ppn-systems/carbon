// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>What finishing the character screen's requests asks the scene to do.</summary>
internal enum RosterRequestOutcome
{
    /// <summary>Stay on the character screen.</summary>
    None,

    /// <summary>The sign-out finished: go back to the start screen.</summary>
    SignedOut,

    /// <summary>The server accepted the hero: enter the world.</summary>
    EnteredWorld,
}
