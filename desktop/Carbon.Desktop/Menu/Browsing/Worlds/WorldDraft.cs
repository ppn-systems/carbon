// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Economy.Rules;

namespace Carbon.Desktop.Menu.Browsing.Worlds;

/// <summary>
/// The world the Create New World and Edit World form is about: what it starts with, the choices made, the rule for its
/// game mode (an existing world changes it only with cheats allowed) and what saving it does.
/// </summary>
internal sealed class WorldDraft
{
    private LocalWorldEntry? _editing;
    private GameMode _mode;
    private bool _allowCheats;

    /// <summary>Gets whether an existing world is edited rather than a new one made.</summary>
    public bool IsEdit => _editing is not null;

    /// <summary>Gets the name the form starts with.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the seed the form starts with; an edited world keeps its own, which is only shown.</summary>
    public string Seed { get; private set; } = string.Empty;

    /// <summary>Gets whether the game mode may be chosen.</summary>
    public bool CanChangeMode => !this.Rules.IsOneLife && (!this.IsEdit || _allowCheats);

    /// <summary>Gets whether cheats may be allowed at all; a world of one life never allows them (ADR-202 D8).</summary>
    public bool CanAllowCheats => !this.Rules.IsOneLife;

    /// <summary>Gets whether the difficulty may be changed; one life is chosen once.</summary>
    public bool CanChangeDifficulty => _editing is not { Rules.IsOneLife: true };

    /// <summary>Gets or sets whether cheats are allowed; without them an existing world keeps its own game mode.</summary>
    public bool AllowCheats
    {
        get => _allowCheats && this.CanAllowCheats;
        set
        {
            _allowCheats = value && this.CanAllowCheats;
            if (!this.CanChangeMode && _editing is { } world)
            {
                _mode = world.DefaultGameMode;
            }
        }
    }

    /// <summary>Gets or sets the game mode; it is not taken while it cannot be changed.</summary>
    public GameMode Mode
    {
        get => this.Rules.IsOneLife ? GameMode.Survival : _mode;
        set
        {
            if (this.CanChangeMode)
            {
                _mode = value;
            }
        }
    }

    /// <summary>Gets or sets the rules of the world (ADR-202).</summary>
    public WorldRules Rules { get; set; } = WorldRules.Standard;

    /// <summary>Starts a new world.</summary>
    public void OpenCreate() =>
        this.Open(editing: null, GameText.Get("singleplayer.default_name"), WorldSeed.Draw(), GameMode.Survival, allowCheats: false, WorldRules.Standard);

    /// <summary>Starts a new world with a copy of the name of <paramref name="source"/> and its seed and choices.</summary>
    public void OpenRecreate(LocalWorldEntry source)
    {
        ArgumentNullException.ThrowIfNull(source);
        this.Open(
            editing: null,
            GameText.Format("singleplayer.copy_name", new TextArg("name", source.Name)),
            source.Seed.ToString(CultureInfo.InvariantCulture),
            source.DefaultGameMode,
            source.AllowCheats,
            source.Rules);
    }

    /// <summary>Starts editing <paramref name="world"/>.</summary>
    public void OpenEdit(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Open(world, world.Name, world.Seed.ToString(CultureInfo.InvariantCulture), world.DefaultGameMode, world.AllowCheats, world.Rules);
    }

    /// <summary>
    /// Saves the edited world, or creates the new one, under <paramref name="name"/>. A world that cannot be written is
    /// <see langword="null"/>.
    /// </summary>
    public LocalWorldEntry? Save(ILocalWorldStore worlds, string name, string seed)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        ArgumentNullException.ThrowIfNull(name);
        string trimmed = name.Trim();
        string worldName = trimmed.Length > 0 ? trimmed : GameText.Get("singleplayer.default_name");
        try
        {
            return _editing is { } target
                ? worlds.Update(target.Id, worldName, this.AllowCheats, this.Mode, this.Rules)
                : worlds.Create(worldName, WorldSeed.Resolve(seed), this.AllowCheats, this.Mode, this.Rules);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
            return null;
        }
    }

    private void Open(LocalWorldEntry? editing, string name, string seed, GameMode mode, bool allowCheats, WorldRules rules)
    {
        this.Rules = rules;
        _editing = editing;
        this.Name = name;
        this.Seed = seed;
        _mode = mode;
        _allowCheats = allowCheats;
    }
}
