// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Farming;

/// <summary>One crop of <c>farming.json</c>.</summary>
public sealed class CropDocument
{
    /// <summary>Gets or sets the crop, a lower_snake <c>CropKind</c> name.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the item code of the seed.</summary>
    public string Seed { get; set; } = string.Empty;

    /// <summary>Gets or sets the item code of the harvest.</summary>
    public string Produce { get; set; } = string.Empty;

    /// <summary>Gets or sets the real minutes of watered growth until ripe.</summary>
    public int GrowMinutes { get; set; }
}
