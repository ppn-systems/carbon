// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The pictures of the tall pieces: every look of every piece, all painted off the frame when the underworld is entered
/// and let go when it is left, so that no more are ever held than there are. Used by the render thread alone.
/// </summary>
internal sealed class RuinPictures
{
    public const int Kinds = (int)RuinPieceKind.KneelingFigure + 1;

    private Task<RuinPicture[]>? _painting;

    /// <summary>Gets whether pictures are held or being painted.</summary>
    public bool Held => _painting is not null;

    /// <summary>Gets the painting in hand, completed once every picture is there; for a test to wait on.</summary>
    public Task Painting => _painting ?? Task.CompletedTask;

    /// <summary>Says whether the player is in the underworld; called once a frame, and does nothing while that stands.</summary>
    public void Stand(bool underworld)
    {
        if (!underworld)
        {
            _painting = null;
        }
        else
        {
            _painting ??= Task.Run(PaintAll);
        }
    }

    /// <summary>
    /// Gets the picture of one look of a piece, or <see langword="null"/> while it is being painted: the footing under it
    /// shows until then.
    /// </summary>
    public RuinPicture? Of(RuinPieceKind kind, int look) =>
        _painting is { IsCompletedSuccessfully: true } done ? done.Result[((int)kind * RuinPiecePainter.Looks) + look] : null;

    private static RuinPicture[] PaintAll()
    {
        RuinPicture[] all = new RuinPicture[Kinds * RuinPiecePainter.Looks];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = RuinPiecePainter.Compose((RuinPieceKind)(i / RuinPiecePainter.Looks), i % RuinPiecePainter.Looks);
        }

        return all;
    }
}
