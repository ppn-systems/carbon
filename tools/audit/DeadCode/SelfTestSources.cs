// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace DeadCode;

/// <summary>The sources <see cref="SelfTest"/> compiles, and the rows their report must have.</summary>
internal static class SelfTestSources
{
    public const string Engine = """
        using System;
        namespace Audit;
        public sealed class MarkAttribute : Attribute { }

        // Its members only call each other: nobody outside names the type.
        public sealed class Loop
        {
            public void Left() => this.Right();
            public void Right() => this.Left();
        }

        public static class Tested { public static void OnlyInTest() { } }
        public static class Rendered { public static void OnlyInGenerated() { } }

        public interface IShape { int Area(); }
        public sealed class Square : IShape { public int Area() => 1; }

        public static class Sizes { public const int Default = 1; }
        public abstract class Base
        {
            protected Base(int size) => Console.WriteLine(size);
            public abstract void Act();
            public void Store(int value) => Console.WriteLine(value);
        }
        public sealed class Derived : Base
        {
            public Derived() : base(Sizes.Default) { }
            public override void Act() { }
            public void Run(int passed) => base.Store(passed);
        }

        public static class Extensions { public static int Twice(this int value) => value * 2; }

        public sealed class Numbers { public NumberCursor GetEnumerator() => new(); }
        public sealed class NumberCursor
        {
            public bool MoveNext() => false;
            public int Current => 0;
        }
        public sealed class Pairs { public PairCursor GetEnumerator() => new(); }
        public sealed class PairCursor
        {
            public bool MoveNext() => false;
            public (int, int) Current => default;
        }

        public static partial class Parts
        {
            static partial void Hook(int count);
            public static void Fire() => Hook(1);
        }
        public static partial class Parts
        {
            static partial void Hook(int count) { }
        }

        public static class Calls
        {
            public static void Passed(int kept) { }
            public static void Direct(int ignored) { }
        }

        public enum Colour { Red, Green }
        public sealed class Marked { [Mark] public int Tagged; }

        public static class Entry
        {
            public static void Main()
            {
                IShape shape = new Square();
                Console.WriteLine(shape.Area());
                Derived derived = new();
                Base seen = derived;
                seen.Act();
                derived.Run(2);
                Console.WriteLine(3.Twice());
                foreach (int number in new Numbers()) { }
                foreach ((int left, int right) in new Pairs()) { }
                Parts.Fire();
                Action<int> group = Calls.Passed;
                Calls.Direct(1);
                Console.WriteLine(Colour.Red);
                Console.WriteLine(new Marked());
            }
        }
        """;

    public const string Generated = """
        namespace Audit;
        internal static class Output { public static void Write() => Rendered.OnlyInGenerated(); }
        """;

    public const string Tests = """
        public static class Cases { public static void Check() => Audit.Tested.OnlyInTest(); }
        """;

    /// <summary>Status and symbol of every row. <c>Entry</c> is a type nobody names; its <c>Main</c> is never judged.</summary>
    public static readonly string[] Rows =
    [
        "unreferenced Loop",
        "unreferenced Entry",
        "test-only Tested",
        "test-only Tested.OnlyInTest()",
        "generated-only Rendered",
        "generated-only Rendered.OnlyInGenerated()",
        "unused-parameter Calls.Direct(int) :: ignored",
    ];
}
