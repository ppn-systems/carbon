// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.Intrinsics;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Noise;

/// <summary>
/// Deterministic, zero-allocation 2D Simplex noise generator.
/// Evaluates smooth, continuous coherent gradient noise in the range [-1.0, 1.0].
/// </summary>
public sealed class SimplexNoise2D
{
    private const float F2 = 0.366025403784439f; // 0.5 * (sqrt(3) - 1)
    private const float G2 = 0.211324865405187f; // (3 - sqrt(3)) / 6

    // The eight directions a corner can point in, by the low three bits of its hash.
    private static ReadOnlySpan<float> GradientX => [1f, -1f, 1f, -1f, 1f, -1f, 0f, 0f];

    private static ReadOnlySpan<float> GradientY => [1f, 1f, -1f, -1f, 0f, 0f, 1f, -1f];

    private readonly byte[] _perm = new byte[512];

    /// <summary>
    /// Initializes a new instance of the <see cref="SimplexNoise2D"/> class with a deterministic seed.
    /// </summary>
    /// <param name="seed">Seed for permutation table generation.</param>
    public SimplexNoise2D(ulong seed)
    {
        byte[] source = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            source[i] = (byte)i;
        }

        DeterministicRandom rng = new(seed);
        for (int i = 255; i > 0; i--)
        {
            int swapIdx = rng.NextInt(0, i + 1);
            (source[i], source[swapIdx]) = (source[swapIdx], source[i]);
        }

        for (int i = 0; i < 512; i++)
        {
            _perm[i] = source[i & 255];
        }
    }

    /// <summary>
    /// Evaluates 2D simplex noise at the specified continuous coordinates.
    /// </summary>
    /// <param name="x">X world coordinate.</param>
    /// <param name="y">Y world coordinate.</param>
    /// <returns>Noise value normalized in the range [-1.0, 1.0].</returns>
    public float Evaluate(float x, float y)
    {
        float s = (x + y) * F2;
        int i = FastFloor(x + s);
        int j = FastFloor(y + s);

        float t = (i + j) * G2;
        float x0 = x - (i - t);
        float y0 = y - (j - t);

        // The middle corner lies right of the first below the diagonal of the cell, above it otherwise.
        int i1 = x0 > y0 ? 1 : 0;
        int j1 = 1 - i1;
        int ii = i & 255;
        int jj = j & 255;
        byte[] perm = _perm;
        int g0 = perm[ii + perm[jj]] & 7;
        int g1 = perm[ii + i1 + perm[jj + j1]] & 7;
        int g2 = perm[ii + 1 + perm[jj + 1]] & 7;

        // The three corners at once, one to a lane; the fourth lane stays zero. Which corners reach the point changes from
        // call to call, so a branch for each is guessed wrong too often. Every operation and its order is part of the world:
        // no fused multiply-add, or the land of a seed changes.
        Vector128<float> skew = Vector128.Create(0f, G2, 2f * G2, 0f);
        Vector128<float> dx = Vector128.Create(x0) - Vector128.Create(0f, i1, 1f, 0f) + skew;
        Vector128<float> dy = Vector128.Create(y0) - Vector128.Create(0f, j1, 1f, 0f) + skew;
        Vector128<float> reach = Vector128.Create(0.5f) - (dx * dx) - (dy * dy);
        Vector128<float> reached = Vector128.GreaterThan(reach, Vector128<float>.Zero);
        reach *= reach;
        Vector128<float> slope =
            (Vector128.Create(GradientX[g0], GradientX[g1], GradientX[g2], 0f) * dx) +
            (Vector128.Create(GradientY[g0], GradientY[g1], GradientY[g2], 0f) * dy);
        Vector128<float> corners = (reach * reach * slope) & reached;

        // Scale result to [-1, 1]
        return 70.0f * (corners.GetElement(0) + corners.GetElement(1) + corners.GetElement(2));
    }

    private static int FastFloor(float x)
    {
        int xi = (int)x;
        return x < xi ? xi - 1 : xi;
    }
}
