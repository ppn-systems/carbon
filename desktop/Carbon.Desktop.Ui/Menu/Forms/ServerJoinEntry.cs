// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>What the player has typed and ticked on a join card, as it is read to be sent.</summary>
internal readonly record struct ServerJoinEntry(string Name, string Password, string Confirm, bool RememberMe);
