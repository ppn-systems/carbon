// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>The result of one <see cref="CharacterRosterRequests.Poll"/>.</summary>
/// <param name="Outcome">Whether the scene should leave.</param>
/// <param name="HeroCreated">A hero was created; the roster is being reloaded.</param>
/// <param name="RosterLoadedEmpty">A roster arrived with no hero.</param>
internal readonly record struct RosterPollOutcome(RosterRequestOutcome Outcome, bool HeroCreated, bool RosterLoadedEmpty);
