// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>What a plant shows now.</summary>
/// <param name="Picture">The picture of its crop and stage, the taller one if it has grown.</param>
/// <param name="Taller">Whether it has grown in the second half of its stage.</param>
internal readonly record struct CropLook(CropPicture Picture, bool Taller);
