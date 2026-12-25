// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>
/// Summary returned after validating external <c>.cvg.json</c> vector assets.
/// </summary>
/// <param name="CharactersValidated">Count of character presets validated.</param>
/// <param name="MonstersValidated">Count of monster rigs validated.</param>
/// <param name="NpcsValidated">Count of NPC rigs validated.</param>
/// <param name="ItemsValidated">Count of item blueprints validated.</param>
/// <param name="PropsValidated">Count of natural prop/tree blueprints validated.</param>
/// <param name="BiomesValidated">Count of biome blueprints validated.</param>
/// <param name="StructuresValidated">Count of structure blueprints validated.</param>
/// <param name="RidesValidated">Count of mounts and boats validated.</param>
/// <param name="RasterImagesFound">Count of unexpected raster image files (<c>.png</c>/<c>.jpg</c>) found inside the art folder.</param>
public readonly record struct VectorArtValidationSummary(
    int CharactersValidated,
    int MonstersValidated,
    int NpcsValidated,
    int ItemsValidated,
    int PropsValidated,
    int BiomesValidated,
    int StructuresValidated,
    int RidesValidated,
    int RasterImagesFound);
