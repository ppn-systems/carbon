// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu;

/// <summary>Result of entering a world from the saved profile, distinguishing character-name conflicts (ADR-075).</summary>
internal readonly record struct WorldEntryOutcome(bool Succeeded, string Message, bool NameTaken = false, bool MustChoose = false);
