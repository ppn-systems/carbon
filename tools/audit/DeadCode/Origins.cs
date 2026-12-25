// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace DeadCode;

/// <summary>Every kind of code that uses a symbol.</summary>
internal readonly record struct Origins(bool Product, bool Test, bool Generated)
{
    public static Origins From(Origin origin) => default(Origins).With(origin);

    public Origins With(Origin origin) => origin switch
    {
        Origin.Product => this with { Product = true },
        Origin.Test => this with { Test = true },
        _ => this with { Generated = true },
    };

    public Origins With(Origins other) => new(this.Product || other.Product, this.Test || other.Test, this.Generated || other.Generated);
}
