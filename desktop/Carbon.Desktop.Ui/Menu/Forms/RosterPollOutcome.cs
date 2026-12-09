// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Desktop.Ui.Menu.Forms.Character;

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>The result of one <see cref="CharacterRosterRequests.Poll"/>.</summary>
/// <param name="Outcome">Whether the scene should leave.</param>
/// <param name="CharacterCreated">A character was created; the roster is being reloaded.</param>
/// <param name="RosterLoadedEmpty">A roster arrived with no character.</param>
internal readonly record struct RosterPollOutcome(RosterRequestOutcome Outcome, bool CharacterCreated, bool RosterLoadedEmpty);
