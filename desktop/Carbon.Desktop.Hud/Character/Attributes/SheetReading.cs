// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>What a value of the sheet is written from: a hero's numbers, the synced rules and the level they are read at.</summary>
internal readonly record struct SheetReading(DerivedCharacterStats Stats, ProgressionConfig Config, int Level);
