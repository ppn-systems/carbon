// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Character panel model (ADR-021): the derived stats of the local character and, while a <c>+</c> button is hovered,
/// the stats one more point in that attribute would give. Everything comes from the synced <c>progression.json</c>
/// and <c>items.json</c> through <see cref="CharacterStatCalculator"/>, the same code the server runs, so the preview
/// matches what the server will compute. The server still decides whether a point can be spent.
/// </summary>
internal sealed class CharacterStatsPreview
{
    /// <summary>Allocatable attributes in panel order.</summary>
    public static readonly ImmutableArray<PrimaryAttributeId> Attributes =
    [
        PrimaryAttributeId.MaxHealth,
        PrimaryAttributeId.MaxMana,
        PrimaryAttributeId.Attack,
        PrimaryAttributeId.SpellPower,
        PrimaryAttributeId.Defense,
        PrimaryAttributeId.MagicResist,
        PrimaryAttributeId.MaxStamina,
        PrimaryAttributeId.Critical,
        PrimaryAttributeId.Agility,
    ];

    /// <summary>Number of derived stat lines shown.</summary>
    public const int DisplayRowCount = 14;

    private readonly CharacterProgressionState _current = new();
    private readonly CharacterProgressionState _preview = new();
    private ProgressionConfig? _describedConfig;
    private ILocalizer? _describedLanguage;
    private readonly string[] _perPoint = new string[Attributes.Length];
    private readonly string[] _cachedDisplayStats = new string[DisplayRowCount];
    private readonly bool[] _cachedPreviewChanged = new bool[DisplayRowCount];
    private DerivedCharacterStats _cachedCurrentStats;
    private DerivedCharacterStats _cachedPreviewStats;
    private ProgressionConfig? _cachedStatsConfig;
    private int _cachedStatsLevel = -1;
    private bool _hasPreviewCached;
    private bool _statsCacheValid;
    private InventoryContainer? _inventory;

    /// <summary>Gets the config the last <c>Update</c> used (<see langword="null"/> before the first sync).</summary>
    public ProgressionConfig? Config { get; private set; }

    /// <summary>Gets the current derived stats.</summary>
    public DerivedCharacterStats Current { get; private set; }

    /// <summary>Gets the stats with one more point in <see cref="PreviewAttribute"/> (equal to <see cref="Current"/> without a preview).</summary>
    public DerivedCharacterStats Preview { get; private set; }

    /// <summary>Gets the attribute being previewed, if any.</summary>
    public PrimaryAttributeId? PreviewAttribute { get; private set; }

    /// <summary>Gets the character level used.</summary>
    public int Level { get; private set; } = 1;

    /// <summary>Gets the attribute names shown in the panel.</summary>
    /// <param name="attribute">Attribute.</param>
    /// <returns>Display name.</returns>
    public static string NameOf(PrimaryAttributeId attribute) => attribute switch
    {
        PrimaryAttributeId.MaxHealth => GameText.Get("attribute.max_health"),
        PrimaryAttributeId.MaxMana => GameText.Get("attribute.max_mana"),
        PrimaryAttributeId.Attack => GameText.Get("attribute.attack"),
        PrimaryAttributeId.SpellPower => GameText.Get("attribute.spell_power"),
        PrimaryAttributeId.Defense => GameText.Get("attribute.defense"),
        PrimaryAttributeId.MagicResist => GameText.Get("attribute.magic_resist"),
        PrimaryAttributeId.MaxStamina => GameText.Get("attribute.max_stamina"),
        PrimaryAttributeId.Critical => GameText.Get("attribute.critical"),
        PrimaryAttributeId.Agility => GameText.Get("attribute.agility"),
        _ => attribute.ToString(),
    };

    /// <summary>
    /// Recomputes from the read views. Returns <see langword="false"/> (and keeps no stats) until <c>progression.json</c>
    /// has been synced.
    /// </summary>
    public bool Update(IWorldReadModel world, ProgressionConfig? config, PrimaryAttributeId? hovered)
    {
        ArgumentNullException.ThrowIfNull(world);
        IWorldCombatView combat = world;
        IWorldInventoryView inventory = world;
        Span<uint> points = stackalloc uint[Attributes.Length];
        for (int i = 0; i < Attributes.Length; i++)
        {
            points[i] = combat.GetAttributePoints(Attributes[i]);
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int stage = config?.GetEquivalentStage(combat.LocalPlayerPower) ?? 1;
        // The race's numbers, a mod's race among them, as the server's own config lists them (ADR-042).
        StatBlock? race = world.Races.Current?.FindRace(world.LocalPlayerRaceId)?.StatModifiers;
        return this.Update(config, inventory.Items.Rules, stage, combat.LocalPlayerPotential, points, slots, inventory.SelectedHotbarSlot, hovered, combat.LocalPlayerPower, race);
    }

    /// <summary>Recomputes from explicit inputs (see the read-model overload).</summary>
    public bool Update(
        ProgressionConfig? config,
        ItemRules rules,
        int stage,
        ulong potential,
        ReadOnlySpan<uint> attributePoints,
        ReadOnlySpan<ItemSlot> slots,
        byte selectedHotbarSlot,
        PrimaryAttributeId? hovered,
        ulong power = ulong.MaxValue,
        StatBlock? raceModifiers = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.Config = config;
        if (config is null)
        {
            this.PreviewAttribute = null;
            return false;
        }

        this.Level = Math.Clamp(stage, 1, ushort.MaxValue);
        for (int i = 0; i < Attributes.Length; i++)
        {
            _current.SetAttribute(Attributes[i], i < attributePoints.Length ? attributePoints[i] : 0U);
        }

        InventoryContainer inventory = this.FillInventory(slots);
        this.Current = CharacterStatCalculator.Compute(rules, config, inventory, selectedHotbarSlot, _current, raceModifiers);

        if (hovered is PrimaryAttributeId attr &&
            config.Attributes.Get(attr) is not null)
        {
            AttributeCostConfig costCurve = config.GetAttributeCost(attr);
            uint curSteps = _current.GetAttribute(attr);
            if (config.GetRemainingSteps(attr, curSteps, power) > 0U &&
                potential >= costCurve.ComputeBatchCost(curSteps, 1))
            {
                _current.CopyTo(_preview);
                _preview.AddAttribute(attr, 1U);
                this.Preview = CharacterStatCalculator.Compute(rules, config, inventory, selectedHotbarSlot, _preview, raceModifiers);
                this.PreviewAttribute = attr;
                return true;
            }
        }

        this.Preview = this.Current;
        this.PreviewAttribute = null;
        return true;
    }

    /// <summary>Gets the per-point effect line of <paramref name="attribute"/>, e.g. <c>"+14 HP  +0.7 DEF"</c>.</summary>
    /// <param name="attribute">Attribute.</param>
    /// <returns>The line (empty before the first sync).</returns>
    public string DescribePerPoint(PrimaryAttributeId attribute)
    {
        ProgressionConfig? config = this.Config;
        if (config is null)
        {
            return string.Empty;
        }

        ILocalizer language = GameText.Current;
        if (!ReferenceEquals(config, _describedConfig) || !ReferenceEquals(language, _describedLanguage))
        {
            for (int i = 0; i < Attributes.Length; i++)
            {
                StatBlock? block = config.Attributes.Get(Attributes[i]);
                _perPoint[i] = block is null ? string.Empty : Describe(block);
            }

            _describedConfig = config;
            _describedLanguage = language;
        }

        int index = Attributes.IndexOf(attribute);
        return index < 0 ? string.Empty : _perPoint[index];
    }

    /// <summary>Gets the label of stat line <paramref name="index"/>.</summary>
    /// <param name="index">Line index (<c>0..DisplayRowCount-1</c>).</param>
    /// <returns>Label.</returns>
    public static string StatLabel(int index) => index switch
    {
        0 => GameText.Get("stat.max_hp"),
        1 => GameText.Get("stat.max_mp"),
        2 => GameText.Get("stat.stamina"),
        3 => GameText.Get("stat.atk"),
        4 => GameText.Get("stat.matk"),
        5 => GameText.Get("stat.def"),
        6 => GameText.Get("stat.mres"),
        7 => GameText.Get("stat.crit"),
        8 => GameText.Get("stat.crit_dmg"),
        9 => GameText.Get("stat.atk_speed"),
        10 => GameText.Get("stat.move_speed"),
        11 => GameText.Get("stat.evasion"),
        12 => GameText.Get("stat.hp_regen"),
        13 => GameText.Get("stat.mp_regen"),
        _ => string.Empty,
    };

    /// <summary>
    /// Formats stat line <paramref name="index"/> of <paramref name="stats"/>. Defense, magic resist and evasion show the
    /// reduction or dodge chance against a monster of the character's own level.
    /// </summary>
    /// <param name="index">Line index.</param>
    /// <param name="stats">Stats to format.</param>
    /// <returns>The value text.</returns>
    public string FormatStat(int index, in DerivedCharacterStats stats)
    {
        ProgressionConfig? c = this.Config;
        int lv = this.Level;
        return index switch
        {
            0 => Whole(stats.MaxHealth),
            1 => Whole(stats.MaxMana),
            2 => Whole(stats.MaxStamina),
            3 => Percent(stats.AttackMultiplier),
            4 => Percent(stats.SpellPowerMultiplier),
            5 => c is null ? Whole(stats.Defense) : $"{Whole(stats.Defense)} ({WholePct(c.Mitigation.Physical.Evaluate(stats.Defense, lv))})",
            6 => c is null ? Whole(stats.MagicResist) : $"{Whole(stats.MagicResist)} ({WholePct(c.Mitigation.Magical.Evaluate(stats.MagicResist, lv))})",
            7 => Pct(stats.CritChance),
            8 => Pct(stats.CritDamage),
            9 => Percent(stats.AttackSpeedMultiplier),
            10 => Percent(stats.MoveSpeedMultiplier),
            11 => c is null ? Whole(stats.Evasion) : Pct(c.GetEvasionChance(in stats, lv)),
            12 => string.Create(CultureInfo.InvariantCulture, $"{stats.HealthRegenPerSecond:0.#}/s"),
            13 => string.Create(CultureInfo.InvariantCulture, $"{stats.ManaRegenPerSecond:0.#}/s"),
            _ => string.Empty,
        };
    }

    /// <summary>Gets whether stat line <paramref name="index"/> would change with the previewed point.</summary>
    /// <param name="index">Line index.</param>
    /// <returns><see langword="true"/> when the preview differs.</returns>
    internal bool PreviewChanges(int index) =>
        this.PreviewAttribute is not null &&
        !string.Equals(this.FormatStat(index, this.Current), this.FormatStat(index, this.Preview), StringComparison.Ordinal);

    /// <summary>Gets the cached display text and preview-change flag for stat line <paramref name="index"/> without per-frame allocations.</summary>
    public string GetDisplayStat(int index, out bool changes)
    {
        this.EnsureDisplayCache();
        changes = _cachedPreviewChanged[index];
        return _cachedDisplayStats[index];
    }

    private void EnsureDisplayCache()
    {
        bool hasPreview = this.PreviewAttribute is not null;
        if (_statsCacheValid &&
            _hasPreviewCached == hasPreview &&
            _cachedStatsLevel == this.Level &&
            ReferenceEquals(_cachedStatsConfig, this.Config) &&
            _cachedCurrentStats.Equals(this.Current) &&
            (!hasPreview || _cachedPreviewStats.Equals(this.Preview)))
        {
            return;
        }

        _cachedCurrentStats = this.Current;
        _cachedPreviewStats = this.Preview;
        _cachedStatsConfig = this.Config;
        _cachedStatsLevel = this.Level;
        _hasPreviewCached = hasPreview;
        for (int i = 0; i < DisplayRowCount; i++)
        {
            string currentText = this.FormatStat(i, in _cachedCurrentStats);
            if (hasPreview)
            {
                string previewText = this.FormatStat(i, in _cachedPreviewStats);
                bool changed = !string.Equals(currentText, previewText, StringComparison.Ordinal);
                _cachedPreviewChanged[i] = changed;
                _cachedDisplayStats[i] = changed ? previewText : currentText;
            }
            else
            {
                _cachedPreviewChanged[i] = false;
                _cachedDisplayStats[i] = currentText;
            }
        }

        _statsCacheValid = true;
    }

    internal static string Describe(StatBlock b, uint steps = 1U)
    {
        StringBuilder sb = new(48);
        Append(sb, b.MaxHealth * steps, "stat.unit_hp", percent: false);
        Append(sb, b.MaxMana * steps, "stat.unit_mp", percent: false);
        Append(sb, b.Attack * steps, "stat.unit_atk", percent: true);
        Append(sb, b.SpellPower * steps, "stat.unit_matk", percent: true);
        Append(sb, b.Defense * steps, "stat.unit_def", percent: false);
        Append(sb, b.MagicResist * steps, "stat.unit_mres", percent: false);
        Append(sb, b.CritChance * steps, "stat.unit_crit", percent: true);
        Append(sb, b.CritDamage * steps, "stat.unit_crit_dmg", percent: true);
        Append(sb, b.AttackSpeed * steps, "stat.unit_aspd", percent: true);
        Append(sb, b.MoveSpeed * steps, "stat.unit_mspd", percent: true);
        Append(sb, b.Evasion * steps, "stat.unit_eva", percent: false);
        Append(sb, b.MaxStamina * steps, "stat.unit_sta", percent: false);
        Append(sb, b.HealthRegen * steps, "stat.unit_hp_regen", percent: false);
        Append(sb, b.ManaRegen * steps, "stat.unit_mp_regen", percent: false);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, float value, string unitKey, bool percent)
    {
        if (value <= 0f)
        {
            return;
        }

        if (sb.Length > 0)
        {
            _ = sb.Append(' ');
        }

        // "+14 HP" for flat values, "+1.2% ATK" for fractions.
        float display = percent ? value * 100f : value;
        string formatted = !percent && display >= 1000f && MathF.Abs(display - MathF.Round(display)) < 0.01f
            ? PowerNumberFormatter.FormatExact((ulong)MathF.Round(display))
            : display.ToString("0.##", CultureInfo.InvariantCulture);
        _ = sb.Append('+')
            .Append(formatted)
            .Append(percent ? "% " : " ")
            .Append(GameText.Get(unitKey));
    }

    private static string Whole(float v) => ((int)MathF.Round(v)).ToString(CultureInfo.InvariantCulture);

    private static string WholePct(float fraction) => string.Create(CultureInfo.InvariantCulture, $"{fraction * 100f:0}%");

    private static string Pct(float fraction) => string.Create(CultureInfo.InvariantCulture, $"{fraction * 100f:0.#}%");

    private static string Percent(float multiplier) => string.Create(CultureInfo.InvariantCulture, $"{multiplier * 100f:0}%");

    private InventoryContainer FillInventory(ReadOnlySpan<ItemSlot> slots)
    {
        _inventory ??= new InventoryContainer(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < slots.Length && i < _inventory.Capacity; i++)
        {
            _inventory.SetSlot(i, in slots[i]);
        }

        return _inventory;
    }
}
