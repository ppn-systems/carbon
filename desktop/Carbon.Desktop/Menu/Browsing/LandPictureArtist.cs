// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>Makes the picture of a seed's land: surveys it with the settings the world will have, and paints it.</summary>
internal sealed class LandPictureArtist(ILandSettings land, Func<IVectorArtLibrary?> art)
{
    /// <summary>How many of the widest lands a picture names.</summary>
    public const int NamedLands = 3;

    /// <summary>Gets the picture of <paramref name="seed"/>; <see langword="null"/> when there is no land to show.</summary>
    public LandPicture? Draw(ulong seed, CancellationToken cancellationToken)
    {
        if (land.Below(seed) is not { } settings)
        {
            return null;
        }

        LandSurvey survey = LandSurveyor.Survey(settings, cancellationToken);
        byte[] pixels = LandSurveyPainter.Paint(survey, art());
        cancellationToken.ThrowIfCancellationRequested();
        return new LandPicture(survey.Side, pixels, survey.WidestLands(NamedLands));
    }
}
