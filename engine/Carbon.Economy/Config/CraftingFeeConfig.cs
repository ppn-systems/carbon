// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Config;

/// <summary>
/// Root of <c>resources/config/crafting_fees.json</c>, synced to clients so they can show a fee before the server charges it
/// (ADR-115). Fee = flat station fee + output value × <see cref="OutputValueRateBps"/>.
/// </summary>
public sealed record CraftingFeeConfig
{
    /// <summary>Name of the config document.</summary>
    public const string DocumentName = "crafting_fees";

    /// <summary>File name of the config document.</summary>
    public const string FileName = DocumentName + ".json";

    /// <summary>Gets the flat fee for hand crafting.</summary>
    public long None { get; set; }

    /// <summary>Gets the flat fee at a workbench.</summary>
    public long Workbench { get; set; }

    /// <summary>Gets the flat fee at a forge (fuel).</summary>
    public long Forge { get; set; } = 2;

    /// <summary>Gets the flat fee at a stove (fuel).</summary>
    public long Stove { get; set; } = 1;

    /// <summary>Gets the flat fee at an alchemy table (reagents).</summary>
    public long Alchemy { get; set; } = 5;

    /// <summary>Gets the value-proportional fee in basis points of the outputs' base value (applied at stations only).</summary>
    public int OutputValueRateBps { get; set; } = 200;

    /// <summary>
    /// Gets or sets the station-fee percentage by the rarest output's rarity, applied to the whole fee (flat + proportional).
    /// </summary>
    public RarityPercents RarityMultiplierPercent { get; set; } = new();

    /// <summary>Parses and validates a <c>crafting_fees.json</c> document.</summary>
    /// <param name="json">JSON document text.</param>
    /// <returns>The validated config.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or a fee is out of range.</exception>
    public static CraftingFeeConfig LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CraftingFeeConfig? config;
        try
        {
            config = JsonSerializer.Deserialize(json, CraftingFeeJsonContext.Default.CraftingFeeConfig);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{FileName} is malformed: {ex.Message}", ex);
        }

        if (config is null)
        {
            throw new InvalidDataException($"{FileName} is empty.");
        }

        if (config.None < 0 || config.Workbench < 0 || config.Forge < 0 || config.Stove < 0 || config.Alchemy < 0 ||
            config.OutputValueRateBps is < 0 or > 10000)
        {
            throw new InvalidDataException($"{FileName}: crafting fees must be >= 0 and outputValueRateBps in [0, 10000].");
        }

        if (config.RarityMultiplierPercent is not { IsValid: true })
        {
            throw new InvalidDataException($"{FileName}: rarityMultiplierPercent values must be >= 0.");
        }

        return config;
    }
}
