using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Types;
using SqlSource.Generation.Types.MappedTypes;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generation.Types.MappedTypes;

public sealed class MappedTypeResolverTests
{
    // Nullable annotations are on, as in a generated model, so that a constraint can forbid null.
    private const string ProjectSource = """
        #nullable enable

        public sealed class TopLevel;

        namespace MyApp
        {
            public readonly record struct UserId(int Value);

            public sealed class Box<T>;

            public class Outer
            {
                public sealed class Inner;

                private sealed class Closed;
            }

            public sealed class Holder<T>
            {
                public sealed class Item;
            }

            internal sealed class Secret;

            public static class Helpers;

            [System.Obsolete]
            public sealed class OldThing;

            [System.Obsolete("Use another.", DiagnosticId = "MYAPP001")]
            public sealed class Flagged;

            [System.Obsolete("Gone.", true)]
            public sealed class Gone;

            [System.Obsolete("Odd.", DiagnosticId = "MY-APP")]
            public sealed class OddId;

            [System.Obsolete("Numbered.", DiagnosticId = "1234")]
            public sealed class Numbered;

            // A pragma takes a keyword as an id, so these are disabled like any other.
            [System.Obsolete("Keyword.", DiagnosticId = "class")]
            public sealed class KeywordId;

            [System.Diagnostics.CodeAnalysis.Experimental("if")]
            public sealed class KeywordTrial;

            [System.Diagnostics.CodeAnalysis.Experimental("TRIAL001")]
            public sealed class Trial;

            [System.Diagnostics.CodeAnalysis.Experimental("TRIAL002")]
            public class TrialOuter
            {
                public sealed class Inner;
            }

            // CS9211 here, and CS9204 at each use.
            [System.Diagnostics.CodeAnalysis.Experimental("")]
            public sealed class Unnamed;

            public interface IShape;

            public sealed class Circle : IShape;

            public sealed class Square;

            public readonly struct Dot : IShape;

            public class Base;

            public sealed class Derived : Base;

            public abstract class Sketch;

            public sealed class NoDefault
            {
                private NoDefault() { }
            }

            public sealed class Form
            {
                public required string Title { get; init; }
            }

            public sealed class SetForm
            {
                [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                public SetForm() => Title = "";

                public required string Title { get; init; }
            }

            public sealed class ValueBox<T>
                where T : struct;

            public sealed class RefBox<T>
                where T : class;

            public sealed class MaybeRefBox<T>
                where T : class?;

            public sealed class RawBox<T>
                where T : unmanaged;

            public sealed class KeyBox<T>
                where T : notnull;

            public sealed class NewBox<T>
                where T : new();

            public sealed class ShapeBox<T>
                where T : IShape;

            public sealed class BaseBox<T>
                where T : Base;

            public sealed class SelfBox<T>
                where T : System.IComparable<T>;

            public sealed class PairBox<T, U>
                where U : T;

            public interface IMakes
            {
                static abstract int Make();
            }

            public interface IMakesByDefault
            {
                static virtual int Make() => 0;
            }

            public interface IMadeHere : IMakes
            {
                static int IMakes.Make() => 1;
            }

            // Interfaces that inherit members they do not implement: none, a static abstract one, one next to an
            // instance one, and a static virtual one.
            public interface IInheritsShape : IShape;

            public interface IInheritsMakes : IMakes;

            public interface IMixed
            {
                static abstract int Make();

                void Other();
            }

            public interface IInheritsMixed : IMixed;

            public interface IInheritsDefault : IMakesByDefault;

            public enum Color
            {
                Red,
            }

            public sealed class EnumBox<T>
                where T : System.Enum;

            public class Nest<T>
            {
                public sealed class Inner<U>
                    where U : T;
            }

            // Constraints with a nullability inside: through a covariant, a contravariant and an invariant type
            // parameter, and through a type parameter used with a ?.
            public sealed class Names<T>
                where T : System.Collections.Generic.IEnumerable<string>;

            public sealed class MaybeNames<T>
                where T : System.Collections.Generic.IEnumerable<string?>;

            public sealed class Sorted<T>
                where T : System.Collections.Generic.IComparer<string>;

            public sealed class MaybeSorted<T>
                where T : System.Collections.Generic.IComparer<string?>;

            public sealed class Listed<T>
                where T : System.Collections.Generic.IList<string>;

            public sealed class Based<T>
                where T : System.Collections.Generic.List<string>;

            public sealed class MaybeItems<T, U>
                where U : System.Collections.Generic.IEnumerable<T?>;

            // The compiler takes the T of System.IEquatable<T> as contravariant for nullability, so string, an
            // IEquatable<string?>, meets IEquatable<string>.
            public sealed class SameBox<T>
                where T : System.IEquatable<T>;

            public sealed class MaybeSame<T>
                where T : System.IEquatable<string?>;

            public sealed class PlainSame : System.IEquatable<string>
            {
                public bool Equals(string? other) => false;
            }

            // Constraints that put a type parameter inside an array, a nested type or another generic, each with a ?.
            public sealed class ArrOf<T, U>
                where U : System.Collections.Generic.IList<T[]>;

            public sealed class ArrIL<T, U>
                where U : System.Collections.Generic.IList<T[]?>;

            public sealed class ItemList<T, U>
                where U : System.Collections.Generic.IList<Holder<T>.Item?>;

            public sealed class ListList<T, U>
                where U : System.Collections.Generic.IList<System.Collections.Generic.List<T>?>;

            // A type nested in a covariant interface converts by the outer one's out too.
            public interface IOuter<out T>
            {
                public interface IInner<out U>;
            }

            public sealed class Inner2 : IOuter<string>.IInner<string>;

            public sealed class Inner3 : IOuter<string?>.IInner<string>;

            public sealed class NullableWords : System.Collections.Generic.List<string?>;

            public readonly struct WordRun : System.Collections.Generic.IEnumerable<string?>
            {
                public System.Collections.Generic.IEnumerator<string?> GetEnumerator() =>
                    throw new System.NotSupportedException();

                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() =>
                    throw new System.NotSupportedException();
            }
        }

        #nullable disable
        namespace MyApp
        {
            // The same constraint as Names<T>'s, written where nullable annotations are off.
            public sealed class OldNames<T>
                where T : System.Collections.Generic.IEnumerable<string>;

            // A type parameter used where nullable annotations are off keeps its argument's nullability.
            public sealed class OldBox<T, U>
                where U : System.Collections.Generic.IList<T>;

            // An invariant type parameter of a constraint written where nullable annotations are off.
            public sealed class OldList<T>
                where T : System.Collections.Generic.IList<string>;
        }
        #nullable enable

        namespace Common
        {
            // The project's own, internal so that the result tells it from the reference's, which is public.
            internal sealed class Clash;
        }
        """;

    private const string OtherSource = """
        namespace Other
        {
            public sealed class Thing;

            internal sealed class Hidden;
        }

        namespace Common
        {
            public sealed class Clash;

            public sealed class Twice;

            public sealed class Dup;

            internal sealed class Unseen;
        }
        """;

    private const string AnotherSource = """
        namespace Common
        {
            public sealed class Twice;

            internal sealed class Dup;

            internal sealed class Unseen;
        }
        """;

    private const string LabSource = """
        [assembly: System.Diagnostics.CodeAnalysis.Experimental("LAB001")]

        namespace Lab
        {
            public sealed class Tool;
        }
        """;

    private const string FriendSource = """
        [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("TestAssembly")]

        namespace Friend
        {
            internal sealed class Shared;
        }
        """;

    // A library with the converter attribute, as the generator gives it to every project, on a type with converters,
    // one without, one whose converter the project cannot call, one whose converter it cannot see, one whose converter
    // is an operator, and one that is no mapped type.
    private const string LibrarySource = """
        namespace Lib
        {
            public readonly record struct Email(string Value)
            {
                [SqlSource.SqlSourceConverter]
                public static Email From(string v) => new(v);

                [SqlSource.SqlSourceConverter]
                public static string To(Email e) => e.Value;
            }

            public sealed class Plain
            {
                public static Plain Make(string v) => new();
            }

            public class Locked
            {
                [SqlSource.SqlSourceConverter]
                protected static Locked From(string v) => new();
            }

            // The compiler does not read the internal members of a reference that shows the project none.
            public sealed class Hidden
            {
                [SqlSource.SqlSourceConverter]
                internal static Hidden From(string v) => new();
            }

            // An operator, which generated code cannot call by name.
            public readonly record struct Celsius(double Value)
            {
                [SqlSource.SqlSourceConverter]
                public static implicit operator Celsius(double v) => new(v);
            }

            // A static class, which can be no property's type.
            public static class Conversions
            {
                [SqlSource.SqlSourceConverter]
                public static Email ToEmail(int v) => new(v.ToString());
            }
        }
        """;

    // A converter of the project's own source, which the attribute's step reads and the resolver leaves alone.
    private const string ConvertingSource = """
        namespace MyApp
        {
            public readonly record struct Phone(string Value)
            {
                [SqlSource.SqlSourceConverter]
                public static Phone From(string v) => new(v);
            }
        }
        """;

    // A library whose assembly, Brought.Client, only a package that the project does not list itself brings, when the
    // build names it so.
    private const string BroughtSource = """
        namespace Brought.Client
        {
            public sealed class AccountId { }

            public sealed class Range<T> { }

            public sealed class Outer<T>
            {
                public sealed class Inner<U> { }
            }
        }
        """;

    // Names that several types answer: Widget in the global namespace and in Zed, whose metadata names sort the other
    // way round from their full names, and Gadget in two namespaces.
    private const string AmbiguousSource = """
        public sealed class Widget;

        namespace Zed
        {
            public sealed class Widget;
        }

        namespace One
        {
            public sealed class Gadget;
        }

        namespace Two
        {
            public sealed class Gadget;
        }
        """;

    private static readonly EquatableArray<string> NoWarnings = EquatableArray<string>.Empty;

    private static readonly EquatableArray<string> NoCandidates = EquatableArray<string>.Empty;

    // A project with the converter attribute and a converter of its own, and the library as a reference.
    private static readonly Lazy<CSharpCompilation> ConvertingProject = new(() =>
        GeneratorHarness.CreateCompilation(
            [
                new SourceFile("/app/SqlSourceGenerateAttribute.g.cs", AttributeSource.Text),
                new SourceFile("/app/MyApp.cs", ConvertingSource),
            ],
            references: [GeneratorHarness.CreateReference(OutputKind.Sql, "Lib", LibrarySource)]
        )
    );

    // The project, with four references: two that share names, public in both, public in one alone, or internal in
    // both, the first of which also has a name of the project; one that shows the project its internals; and one
    // whose assembly is marked [Experimental].
    private static readonly Lazy<CSharpCompilation> Project = new(() =>
        GeneratorHarness.CreateCompilation(
            [new SourceFile("/app/MyApp.cs", ProjectSource)],
            references:
            [
                GeneratorHarness.CreateReference(OutputKind.Sql, "Other", OtherSource),
                GeneratorHarness.CreateReference(OutputKind.Sql, "Another", AnotherSource),
                GeneratorHarness.CreateReference(OutputKind.Sql, "Friend", FriendSource),
                GeneratorHarness.CreateReference(OutputKind.Sql, "Lab", LabSource),
            ]
        )
    );

    // A project with Brought.Client as a reference.
    private static readonly Lazy<CSharpCompilation> BroughtProject = new(() =>
        GeneratorHarness.CreateCompilation(
            [new SourceFile("/app/MyApp.cs", "namespace MyApp;\n\npublic sealed class Local;\n")],
            references: [GeneratorHarness.CreateReference(OutputKind.Sql, "Brought.Client", BroughtSource)]
        )
    );

    // A project whose short names Widget and Gadget each mean several types.
    private static readonly Lazy<CSharpCompilation> AmbiguousProject = new(() =>
        GeneratorHarness.CreateCompilation([new SourceFile("/app/MyApp.cs", AmbiguousSource)])
    );

    [Theory]
    [InlineData("int", nameof(MappedTypeStatus.Found), true, true, "")]
    [InlineData("object", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("object[]", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("string", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.UserId", nameof(MappedTypeStatus.Found), true, true, "")]
    [InlineData("global::System.Uri", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::TopLevel", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.Outer.Inner", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.Holder<int>.Item", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData(
        "global::System.Collections.Generic.List<global::MyApp.UserId>",
        nameof(MappedTypeStatus.Found),
        false,
        true,
        ""
    )]
    [InlineData("global::MyApp.Box<global::System.Uri>", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData(
        "global::System.Collections.Generic.KeyValuePair<int, string>",
        nameof(MappedTypeStatus.Found),
        true,
        true,
        ""
    )]
    [InlineData("int?[]", nameof(MappedTypeStatus.Found), false, true, "", true)]
    [InlineData("int[,]", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("int[][]", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("string[]", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.UserId[]", nameof(MappedTypeStatus.Found), false, true, "", true)]
    [InlineData("global::System.Uri[]", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::System.Collections.Generic.List<int?>", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.Box<global::Other.Thing>", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::MyApp.Missing", nameof(MappedTypeStatus.NotFound), false, false, "")]
    [InlineData("global::MyApp.Box<int, int>", nameof(MappedTypeStatus.NotFound), false, false, "")]
    [InlineData("global::MyApp.Box<global::Other.Missing>", nameof(MappedTypeStatus.NotFound), false, false, "")]
    [InlineData("global::Common.Twice", nameof(MappedTypeStatus.Ambiguous), false, false, "")]
    [InlineData("global::Common.Dup", nameof(MappedTypeStatus.Found), false, true, "")]
    [InlineData("global::Common.Unseen", nameof(MappedTypeStatus.NotAccessible), false, false, "")]
    [InlineData("global::MyApp.Outer.Closed", nameof(MappedTypeStatus.NotAccessible), false, false, "")]
    [InlineData("global::Common.Clash", nameof(MappedTypeStatus.Found), false, false, "")]
    [InlineData("global::Other.Hidden", nameof(MappedTypeStatus.NotAccessible), false, false, "")]
    [InlineData(
        "global::System.Collections.Generic.List<global::Other.Hidden>",
        nameof(MappedTypeStatus.NotAccessible),
        false,
        false,
        ""
    )]
    [InlineData("global::MyApp.Box<global::Other.Hidden>", nameof(MappedTypeStatus.NotAccessible), false, false, "")]
    [InlineData("global::Friend.Shared", nameof(MappedTypeStatus.Found), false, false, "")]
    [InlineData("global::MyApp.Secret", nameof(MappedTypeStatus.Found), false, false, "")]
    [InlineData("global::MyApp.Box<global::MyApp.Secret>", nameof(MappedTypeStatus.Found), false, false, "")]
    [InlineData("global::MyApp.Helpers", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::System.Span<int>", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::System.Void", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::System.Nullable<int>", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData(
        "global::MyApp.Box<global::MyApp.Helpers>",
        nameof(MappedTypeStatus.NotAPropertyType),
        false,
        false,
        ""
    )]
    [InlineData(
        "global::MyApp.Box<global::System.Nullable<int>?>",
        nameof(MappedTypeStatus.NotAPropertyType),
        false,
        false,
        ""
    )]
    [InlineData(
        "global::System.Collections.Generic.List<global::System.Nullable<int>>",
        nameof(MappedTypeStatus.Found),
        false,
        true,
        ""
    )]
    [InlineData("global::System.Nullable<int>[]", nameof(MappedTypeStatus.Found), false, true, "", true)]
    [InlineData("global::System.Nullable<int>?[]", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::MyApp.OldThing", nameof(MappedTypeStatus.Found), false, true, "CS0612,CS0618")]
    [InlineData(
        "global::MyApp.Box<global::MyApp.OldThing>",
        nameof(MappedTypeStatus.Found),
        false,
        true,
        "CS0612,CS0618"
    )]
    [InlineData("global::MyApp.Flagged", nameof(MappedTypeStatus.Found), false, true, "MYAPP001")]
    [InlineData("global::MyApp.Trial", nameof(MappedTypeStatus.Found), false, true, "TRIAL001")]
    [InlineData("global::MyApp.TrialOuter.Inner", nameof(MappedTypeStatus.Found), false, true, "TRIAL002")]
    [InlineData("global::MyApp.Unnamed", nameof(MappedTypeStatus.Found), false, true, "CS9204")]
    [InlineData("global::Lab.Tool", nameof(MappedTypeStatus.Found), false, true, "LAB001")]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::MyApp.Trial, global::MyApp.Box<global::MyApp.OldThing>>",
        nameof(MappedTypeStatus.Found),
        false,
        true,
        "CS0612,CS0618,TRIAL001"
    )]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::MyApp.OldThing, global::MyApp.OldThing>",
        nameof(MappedTypeStatus.Found),
        false,
        true,
        "CS0612,CS0618"
    )]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::MyApp.OldThing, global::MyApp.Helpers>",
        nameof(MappedTypeStatus.NotAPropertyType),
        false,
        false,
        ""
    )]
    [InlineData("Twice", nameof(MappedTypeStatus.Ambiguous), false, false, "")]
    [InlineData("global::MyApp.Gone", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::MyApp.OddId", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::MyApp.Numbered", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    [InlineData("global::MyApp.KeywordId", nameof(MappedTypeStatus.Found), false, true, "class")]
    [InlineData("global::MyApp.KeywordTrial", nameof(MappedTypeStatus.Found), false, true, "if")]
    [InlineData("global::MyApp.Box<global::MyApp.Gone>", nameof(MappedTypeStatus.NotAPropertyType), false, false, "")]
    public void Resolve_Name_GivesItsStatusAndWhatTheTypeIs(
        string name,
        string status,
        bool isValueType,
        bool isPublic,
        string warningIds,
        bool elementIsValueType = false
    )
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        types
            .ShouldHaveSingleItem()
            .ShouldBe(
                new MappedType(
                    name,
                    Enum.Parse<MappedTypeStatus>(status),
                    isValueType,
                    isPublic,
                    warningIds.Length == 0 ? NoWarnings : TestSidecars.Of(warningIds.Split(',')),
                    name,
                    NoCandidates,
                    null,
                    elementIsValueType
                )
            );
    }

    // The null a driver may give for a read as the type: a type of System.Data.SqlTypes has its own, and DBNull.Value
    // is what the driver gives for a type it converts to by reference.
    [Fact]
    public void Resolve_SqlTypesStruct_IsSqlNull() =>
        NullValueOf("global::System.Data.SqlTypes.SqlInt32").ShouldBe(NullValues.SqlNull);

    [Fact]
    public void Resolve_INullableItself_IsSqlNull() =>
        NullValueOf("global::System.Data.SqlTypes.INullable").ShouldBe(NullValues.SqlNull);

    [Theory]
    [InlineData("global::System.IConvertible")]
    [InlineData("global::System.Runtime.Serialization.ISerializable")]
    public void Resolve_InterfaceThatDbNullImplements_IsDbNull(string name) =>
        NullValueOf(name).ShouldBe(NullValues.DbNull);

    // The keyword object is the base map's text, which KnownNullValues covers.
    [Theory]
    [InlineData("global::System.Guid")]
    [InlineData("string")]
    [InlineData("object")]
    [InlineData("int[]")]
    public void Resolve_OrdinaryType_IsNone(string name) => NullValueOf(name).ShouldBe(NullValues.None);

    // A type whose own IsNull the generated code can read keeps it; one with no such IsNull, as an explicit
    // implementation of INullable.IsNull alone, is read through the interface.
    [Theory]
    [InlineData("global::Nulls.PublicFlag")]
    [InlineData("global::Nulls.DerivedFlag")]
    [InlineData("global::Nulls.IFlag")]
    [InlineData("global::Nulls.HidesWithPrivate")]
    public void Resolve_TypeWithItsOwnIsNull_IsSqlNull(string name) =>
        NullValueOf(name, NullsProject.Value).ShouldBe(NullValues.SqlNull);

    [Theory]
    [InlineData("global::Nulls.ExplicitFlag")]
    [InlineData("global::Nulls.ExplicitBox")]
    [InlineData("global::Nulls.PrivateFlag")]
    [InlineData("global::Nulls.StaticFlag")]
    [InlineData("global::Nulls.MethodFlag")]
    [InlineData("global::Nulls.IntFlag")]
    [InlineData("global::Nulls.SetOnlyFlag")]
    [InlineData("global::Nulls.HidesWithInt")]
    [InlineData("global::Nulls.HidesWithMethod")]
    [InlineData("global::Nulls.HidesWithStatic")]
    [InlineData("global::Nulls.IHidesWithInt")]
    [InlineData("global::Nulls.IDiamond")]
    [InlineData("global::Nulls.ProtectedGetFlag")]
    public void Resolve_TypeWithoutItsOwnIsNull_IsSqlNullThroughTheInterface(string name) =>
        NullValueOf(name, NullsProject.Value).ShouldBe(NullValues.SqlNull | NullValues.IsNullThroughInterface);

    // An array is never the driver's null, whatever its element: the check of a SqlInt32[] would not compile.
    [Theory]
    [InlineData("global::System.Data.SqlTypes.SqlInt32[]")]
    [InlineData("global::System.IConvertible[]")]
    public void Resolve_ArrayOfANullableType_IsNone(string name) => NullValueOf(name).ShouldBe(NullValues.None);

    [Fact]
    public void Resolve_TypeNotFound_IsNone() => NullValueOf("global::MyApp.Gone2").ShouldBe(NullValues.None);

    // The types of INullable that the null value's tests read: with an IsNull of their own, a base type's or an
    // inherited interface's, and with none that generated code can read.
    private static readonly Lazy<CSharpCompilation> NullsProject = new(() =>
        GeneratorHarness.CreateCompilation([
            new SourceFile(
                "/app/Nulls.cs",
                """
                using System.Data.SqlTypes;

                namespace Nulls
                {
                    public struct PublicFlag : INullable { public bool IsNull => false; }

                    public class FlagBase : INullable { public bool IsNull => false; }

                    public sealed class DerivedFlag : FlagBase;

                    public interface IFlag : INullable;

                    public sealed class HidesWithPrivate : FlagBase
                    {
                        private new int IsNull => 0;
                    }

                    public sealed class HidesWithInt : FlagBase
                    {
                        public new int IsNull => 0;
                    }

                    public sealed class HidesWithMethod : FlagBase
                    {
                        public new bool IsNull() => false;
                    }

                    public sealed class HidesWithStatic : FlagBase
                    {
                        public static new bool IsNull => false;
                    }

                    public interface IHidesWithInt : INullable
                    {
                        new int IsNull { get; }
                    }

                    public interface IOther
                    {
                        bool IsNull { get; }
                    }

                    public interface IDiamond : INullable, IOther;

                    public sealed class ProtectedGetFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        public bool IsNull { protected get; set; }
                    }

                    public struct ExplicitFlag : INullable { bool INullable.IsNull => false; }

                    public sealed class ExplicitBox : INullable { bool INullable.IsNull => false; }

                    public struct PrivateFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        private bool IsNull => true;
                    }

                    public struct StaticFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        public static bool IsNull => true;
                    }

                    public struct MethodFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        public bool IsNull() => true;
                    }

                    public struct IntFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        public int IsNull => 0;
                    }

                    public struct SetOnlyFlag : INullable
                    {
                        bool INullable.IsNull => false;

                        public bool IsNull
                        {
                            set { }
                        }
                    }
                }
                """
            ),
        ])
    );

    private static NullValues NullValueOf(string name) => NullValueOf(name, Project.Value);

    private static NullValues NullValueOf(string name, CSharpCompilation project) =>
        MappedTypeResolver
            .Resolve(
                project,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types.ShouldHaveSingleItem()
            .NullValue;

    // A generic type is found exactly when the compiler takes it as a property's type, in a file with nullable
    // annotations on as a model's is, without an error or a warning: for each kind of constraint, a type argument
    // that meets it.
    [Theory]
    [InlineData("global::MyApp.ValueBox<int>")]
    [InlineData("global::MyApp.ValueBox<global::MyApp.Dot>")]
    [InlineData("global::MyApp.RefBox<string>")]
    [InlineData("global::MyApp.RefBox<int[]>")]
    [InlineData("global::MyApp.RefBox<global::MyApp.IShape>")]
    [InlineData("global::MyApp.MaybeRefBox<string?>")]
    [InlineData("global::MyApp.RawBox<int>")]
    [InlineData("global::MyApp.RawBox<global::MyApp.Dot>")]
    [InlineData("global::MyApp.KeyBox<string>")]
    [InlineData("global::MyApp.KeyBox<int>")]
    [InlineData("global::System.Collections.Generic.Dictionary<int, string?>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.Circle>")]
    [InlineData("global::MyApp.NewBox<int>")]
    [InlineData("global::MyApp.NewBox<int?>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.UserId>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.SetForm>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.Circle>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.Dot>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.IShape>")]
    [InlineData("global::MyApp.BaseBox<global::MyApp.Derived>")]
    [InlineData("global::MyApp.BaseBox<global::MyApp.Base>")]
    [InlineData("global::MyApp.SelfBox<int>")]
    [InlineData("global::MyApp.SelfBox<string>")]
    [InlineData("global::MyApp.PairBox<object, string>")]
    [InlineData("global::MyApp.PairBox<object, int>")]
    [InlineData("global::MyApp.PairBox<string?, string?>")]
    [InlineData("global::MyApp.PairBox<string?, string>")]
    [InlineData("global::MyApp.Nest<global::MyApp.Base>.Inner<global::MyApp.Derived>")]
    [InlineData("global::MyApp.ValueBox<int>[]")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.ValueBox<int>?>")]
    [InlineData("global::MyApp.EnumBox<global::MyApp.Color>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IMakesByDefault>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IMadeHere>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IMakes[]>")]
    [InlineData("global::System.Collections.Generic.List<global::System.Numerics.INumber<int>[]>")]
    [InlineData("global::System.Collections.Generic.Dictionary<int, string>.KeyCollection")]
    [InlineData("global::System.Collections.Immutable.ImmutableArray<int>.Builder")]
    [InlineData("global::System.Collections.Immutable.ImmutableArray<int>")]
    [InlineData("global::System.Collections.Generic.IEnumerable<string>")]
    [InlineData("global::System.Memory<byte>")]
    [InlineData("global::System.Collections.Generic.KeyValuePair<string, int?>")]
    [InlineData("global::System.Collections.Generic.List<global::System.Nullable<int>>")]
    [InlineData("global::MyApp.PairBox<object?, int?>")]
    [InlineData("global::MyApp.PairBox<global::System.ValueType?, int?>")]
    [InlineData("global::MyApp.PairBox<global::System.Nullable<int>[], int?[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Nullable<int>[][], int?[][]>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<int>, "
            + "global::System.Collections.Generic.List<int>>"
    )]
    [InlineData("global::System.Collections.Generic.List<global::System.Collections.Generic.IEnumerable<string>>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IInheritsShape>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IInheritsDefault>")]
    [InlineData("global::MyApp.Names<global::System.Collections.Generic.List<string>>")]
    [InlineData("global::MyApp.Names<string[]>")]
    [InlineData("global::MyApp.MaybeNames<global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.MaybeNames<global::System.Collections.Generic.List<string>>")]
    [InlineData("global::MyApp.MaybeNames<global::MyApp.NullableWords>")]
    [InlineData("global::MyApp.MaybeNames<global::MyApp.WordRun>")]
    [InlineData("global::MyApp.MaybeNames<string?[]>")]
    [InlineData("global::MyApp.Sorted<global::System.Collections.Generic.Comparer<string?>>")]
    [InlineData("global::MyApp.MaybeSorted<global::System.Collections.Generic.Comparer<string?>>")]
    [InlineData("global::MyApp.Listed<global::System.Collections.Generic.List<string>>")]
    [InlineData("global::MyApp.Based<global::System.Collections.Generic.List<string>>")]
    [InlineData("global::MyApp.MaybeItems<string, global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.MaybeItems<string?, global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.MaybeItems<int, global::System.Collections.Generic.List<int>>")]
    [InlineData("global::MyApp.OldNames<global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.SameBox<string>")]
    [InlineData("global::MyApp.SameBox<int>")]
    [InlineData("global::MyApp.SameBox<global::System.Uri>")]
    [InlineData("global::MyApp.MaybeSame<string>")]
    [InlineData("global::MyApp.ArrIL<string, global::System.Collections.Generic.List<string[]?>>")]
    [InlineData("global::MyApp.OldList<global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<string?>, string[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<object?>, string[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.ICollection<string?>, string[]>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IList<"
            + "global::System.Collections.Generic.IEnumerable<string?>>, "
            + "global::System.Collections.Generic.List<string>[]>"
    )]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<int>, int[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<string[]?>, string[]?[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<string[][]?>, string[][]?[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<int[]?>, int[]?[]>")]
    [InlineData("global::MyApp.OldBox<string, global::System.Collections.Generic.List<string>>")]
    [InlineData("global::MyApp.PairBox<global::MyApp.IOuter<string?>.IInner<string>, global::MyApp.Inner2>")]
    [InlineData("global::MyApp.ArrOf<string?, global::System.Collections.Generic.List<string?[]>>")]
    [InlineData(
        "global::MyApp.ItemList<string, global::System.Collections.Generic.List<global::MyApp.Holder<string>.Item?>>"
    )]
    [InlineData(
        "global::MyApp.ListList<string, global::System.Collections.Generic.List<"
            + "global::System.Collections.Generic.List<string>?>>"
    )]
    [InlineData("global::MyApp.PairBox<string?[], string[]>")]
    [InlineData("global::MyApp.PairBox<object?[], string[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Func<string?>, global::System.Func<string>>")]
    [InlineData("global::MyApp.PairBox<global::System.Action<string>, global::System.Action<string?>>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<object?>, "
            + "global::System.Collections.Generic.List<string>>"
    )]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<"
            + "global::System.Collections.Generic.IEnumerable<string?>>, "
            + "global::System.Collections.Generic.List<string[]>>"
    )]
    [InlineData("global::MyApp.PairBox<global::MyApp.Holder<string?>.Item, global::MyApp.Holder<string?>.Item>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.KeyValuePair<string?, int>?, "
            + "global::System.Collections.Generic.KeyValuePair<string?, int>?>"
    )]
    public void Resolve_GenericNameWhoseArgumentsMeetTheConstraints_IsFound(string name)
    {
        CompilerReports(name).ShouldBeEmpty();
        ResolvedStatusOf(name).ShouldBe(MappedTypeStatus.Found);
    }

    // The same with a type argument that does not meet its constraint, where the compiler reports an error or a
    // warning: the name is no property's type.  A constraint that forbids null is a warning to break.
    [Theory]
    [InlineData("global::System.Collections.Generic.List<global::System.Nullable<string>>")]
    [InlineData("global::MyApp.ValueBox<string>")]
    [InlineData("global::MyApp.ValueBox<int?>")]
    [InlineData("global::MyApp.ValueBox<global::System.Nullable<int>>")]
    [InlineData("global::MyApp.RefBox<int>")]
    [InlineData("global::MyApp.RefBox<string?>")]
    [InlineData("global::MyApp.RawBox<string>")]
    [InlineData("global::MyApp.RawBox<global::System.Collections.Generic.KeyValuePair<int, string>>")]
    [InlineData("global::MyApp.RawBox<int?>")]
    [InlineData("global::MyApp.KeyBox<string?>")]
    [InlineData("global::MyApp.KeyBox<int?>")]
    [InlineData("global::System.Collections.Generic.Dictionary<int?, string>")]
    [InlineData("global::System.Collections.Generic.Dictionary<string?, int>")]
    [InlineData("global::MyApp.EnumBox<global::MyApp.Color?>")]
    [InlineData("global::MyApp.PairBox<global::System.Enum, global::MyApp.Color?>")]
    [InlineData("global::MyApp.PairBox<object, int?>")]
    [InlineData("global::System.Collections.Generic.List<global::System.Numerics.INumber<int>>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IMakes>")]
    [InlineData("global::MyApp.NewBox<string>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.Sketch>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.NoDefault>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.Form>")]
    [InlineData("global::MyApp.NewBox<int[]>")]
    [InlineData("global::MyApp.NewBox<global::MyApp.IShape>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.Square>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.Dot?>")]
    [InlineData("global::MyApp.ShapeBox<global::MyApp.Circle?>")]
    [InlineData("global::MyApp.BaseBox<object>")]
    [InlineData("global::MyApp.SelfBox<global::MyApp.UserId>")]
    [InlineData("global::MyApp.PairBox<string, object>")]
    [InlineData("global::MyApp.PairBox<string, string?>")]
    [InlineData("global::MyApp.Nest<global::MyApp.Derived>.Inner<global::MyApp.Base>")]
    [InlineData("global::System.Collections.Generic.Dictionary<string, global::MyApp.ValueBox<string>>")]
    [InlineData("global::MyApp.ValueBox<string>[]")]
    [InlineData("global::MyApp.ValueBox<int?[]>")]
    [InlineData("global::MyApp.PairBox<int[], int?[]>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IInheritsMakes>")]
    [InlineData("global::System.Collections.Generic.List<global::MyApp.IInheritsMixed>")]
    [InlineData("global::MyApp.Names<global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.Names<global::MyApp.NullableWords>")]
    [InlineData("global::MyApp.Names<global::MyApp.WordRun>")]
    [InlineData("global::MyApp.Names<string?[]>")]
    [InlineData("global::MyApp.Names<global::System.Collections.Generic.IEnumerable<string?>>")]
    [InlineData("global::MyApp.MaybeSorted<global::System.Collections.Generic.Comparer<string>>")]
    [InlineData("global::MyApp.MaybeSame<global::MyApp.PlainSame>")]
    [InlineData("global::MyApp.ArrIL<string, global::System.Collections.Generic.List<string[]>>")]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IList<string>, string?[]>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IList<"
            + "global::System.Collections.Generic.KeyValuePair<string, int>>, "
            + "global::System.Collections.Generic.KeyValuePair<string?, int>[]>"
    )]
    [InlineData("global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<string[]>, string[]?[]>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IList<string[]?[]>, "
            + "global::System.Collections.Generic.List<string[][]>>"
    )]
    [InlineData("global::MyApp.OldBox<string, global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.PairBox<global::MyApp.IOuter<string>.IInner<string>, global::MyApp.Inner3>")]
    [InlineData("global::MyApp.ArrOf<string, global::System.Collections.Generic.List<string?[]>>")]
    [InlineData(
        "global::MyApp.ItemList<string, global::System.Collections.Generic.List<global::MyApp.Holder<string>.Item>>"
    )]
    [InlineData(
        "global::MyApp.ListList<string, global::System.Collections.Generic.List<"
            + "global::System.Collections.Generic.List<string>>>"
    )]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.List<global::MyApp.Holder<string>.Item>, "
            + "global::System.Collections.Generic.List<global::MyApp.Holder<string?>.Item>>"
    )]
    [InlineData("global::MyApp.Listed<global::System.Collections.Generic.List<string?>>")]
    [InlineData("global::MyApp.Based<global::MyApp.NullableWords>")]
    [InlineData("global::MyApp.MaybeItems<int?, global::System.Collections.Generic.List<int>>")]
    [InlineData("global::MyApp.PairBox<string[], string?[]>")]
    [InlineData("global::MyApp.PairBox<global::System.Func<string>, global::System.Func<string?>>")]
    [InlineData("global::MyApp.PairBox<global::System.Action<string?>, global::System.Action<string>>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.List<string>, "
            + "global::System.Collections.Generic.List<string?>>"
    )]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<"
            + "global::System.Collections.Generic.IEnumerable<string>>, "
            + "global::System.Collections.Generic.List<string?[]>>"
    )]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.List<"
            + "global::System.Collections.Generic.IEnumerable<string>>, "
            + "global::System.Collections.Generic.List<"
            + "global::System.Collections.Generic.IEnumerable<string?>>>"
    )]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.IEnumerable<"
            + "global::System.Collections.Generic.KeyValuePair<string, int>>, "
            + "global::System.Collections.Generic.List<global::System.Collections.Generic.KeyValuePair<string?, int>>>"
    )]
    [InlineData("global::MyApp.PairBox<global::MyApp.Holder<string>.Item, global::MyApp.Holder<string?>.Item>")]
    [InlineData(
        "global::MyApp.PairBox<global::System.Collections.Generic.KeyValuePair<string, int>?, "
            + "global::System.Collections.Generic.KeyValuePair<string?, int>?>"
    )]
    public void Resolve_GenericNameWhoseArgumentsBreakAConstraint_IsNotAPropertyType(string name)
    {
        CompilerReports(name).ShouldNotBeEmpty();
        ResolvedStatusOf(name).ShouldBe(MappedTypeStatus.NotAPropertyType);
    }

    // Of two failures in one name, the first in the order of the statuses is the whole's: a missing argument over an
    // inaccessible one, an ambiguous argument over a static one, and an inaccessible argument over a static one or a
    // broken constraint.
    [Theory]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::Other.Hidden, global::MyApp.Missing>",
        nameof(MappedTypeStatus.NotFound)
    )]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::MyApp.Helpers, global::Common.Twice>",
        nameof(MappedTypeStatus.Ambiguous)
    )]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::MyApp.Helpers, global::Other.Hidden>",
        nameof(MappedTypeStatus.NotAccessible)
    )]
    [InlineData(
        "global::System.Collections.Generic.Dictionary<global::Other.Hidden, global::MyApp.ValueBox<string>>",
        nameof(MappedTypeStatus.NotAccessible)
    )]
    public void Resolve_NameWithTwoFailures_GivesTheFirstInTheOrderOfTheStatuses(string name, string status)
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        types.ShouldHaveSingleItem().Status.ShouldBe(Enum.Parse<MappedTypeStatus>(status));
    }

    [Fact]
    public void Resolve_SeveralNames_GivesOneRecordForEachInTheirOrder()
    {
        var names = TestSidecars.Of("global::MyApp.Missing", "global::MyApp.UserId", "int");

        var types = MappedTypeResolver
            .Resolve(Project.Value, names, TransitivePackageAssemblies.None, TestContext.Current.CancellationToken)
            .Types;

        types.ShouldBe([
            new MappedType(
                "global::MyApp.Missing",
                MappedTypeStatus.NotFound,
                false,
                false,
                NoWarnings,
                "global::MyApp.Missing",
                NoCandidates,
                null
            ),
            new MappedType(
                "global::MyApp.UserId",
                MappedTypeStatus.Found,
                true,
                true,
                NoWarnings,
                "global::MyApp.UserId",
                NoCandidates,
                null
            ),
            new MappedType("int", MappedTypeStatus.Found, true, true, NoWarnings, "int", NoCandidates, null),
        ]);
        MappedTypeResolver.Find(types, "global::MyApp.UserId").ShouldBe(types[1]);
        MappedTypeResolver.Find(types, "int").ShouldBe(types[2]);
        MappedTypeResolver.Find(types, "global::MyApp.Missing").ShouldBe(types[0]);
    }

    [Fact]
    public void Resolve_NoNames_GivesEmpty()
    {
        var resolved = MappedTypeResolver.Resolve(
            Project.Value,
            EquatableArray<string>.Empty,
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldBeEmpty();
        resolved.Converters.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_TextThatIsNoType_IsNotFound()
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of("not a type"),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.NotFound);
    }

    [Fact]
    public void Resolve_TypeOfAReferenceWithConverters_GivesThem()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Email"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        resolved.Converters.ShouldBe(EmailConverters);
        resolved.Converters.ShouldAllBe(converter =>
            converter.Origin == ConverterOrigin.MappedType && converter.Location == null
        );
        resolved.Converters[1].Method.ShouldBe("global::Lib.Email.From");
    }

    [Fact]
    public void Resolve_ArrayOfSuchAType_GivesTheElementsConverters()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Email[]"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        resolved.Converters.ShouldBe(EmailConverters);
    }

    [Fact]
    public void Resolve_TypeNamedTwice_GivesItsConvertersOnce()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Email", "global::Lib.Email[]"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.Count.ShouldBe(2);
        resolved.Converters.ShouldBe(EmailConverters);
    }

    [Fact]
    public void Resolve_ConverterOfAReferenceWithAFault_KeepsTheFault()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Locked"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        var converter = resolved.Converters.ShouldHaveSingleItem();
        converter.Method.ShouldBe("global::Lib.Locked.From");
        converter.Fault.ShouldBe("this project cannot call it");
        converter.Origin.ShouldBe(ConverterOrigin.MappedType);
        converter.Location.ShouldBeNull();
    }

    [Fact]
    public void Resolve_OperatorOfAReference_KeepsTheFault()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Celsius"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        var converter = resolved.Converters.ShouldHaveSingleItem();
        converter.DisplayName.ShouldBe("Lib.Celsius.implicit operator Lib.Celsius(double)");
        converter.Fault.ShouldBe("it is an operator");
        converter.Origin.ShouldBe(ConverterOrigin.MappedType);
        converter.Location.ShouldBeNull();
    }

    // An internal member of a reference without InternalsVisibleTo is not in the compilation at all, as in a build.
    [Fact]
    public void Resolve_InternalConverterOfAReference_IsNotSeen()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Hidden"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        resolved.Converters.ShouldBeEmpty();
    }

    // The compiler reads the internal members of a reference only when it shows its internals to the project: one that
    // shows them to another assembly alone, as to its tests, gives the project no internal converter, and one that
    // shows them to the project gives it a converter the project can call.
    [Fact]
    public void Resolve_InternalConverterOfAReferenceWithInternalsVisibleToAnother_IsNotSeen()
    {
        var resolved = ResolveHidden("SomeOtherAssembly");

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        resolved.Converters.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_InternalConverterOfAReferenceWithInternalsVisibleToTheProject_IsAConverter()
    {
        var resolved = ResolveHidden("TestAssembly");

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        var converter = resolved.Converters.ShouldHaveSingleItem();
        converter.Method.ShouldBe("global::TestedLib.Hidden.From");
        converter.Fault.ShouldBeNull();
        converter.Origin.ShouldBe(ConverterOrigin.MappedType);
    }

    [Fact]
    public void Resolve_TypeOfTheProject_GivesNoConverters()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::MyApp.Phone"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.Found);
        resolved.Converters.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_TypeWithoutConverters_GivesNone()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Plain", "global::System.Uri", "int"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.Count.ShouldBe(3);
        resolved.Converters.ShouldBeEmpty();
    }

    // A name that fails gives no converters, though its type has some.
    [Fact]
    public void Resolve_NameThatFails_GivesNoConverters()
    {
        var resolved = MappedTypeResolver.Resolve(
            ConvertingProject.Value,
            TestSidecars.Of("global::Lib.Conversions"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );

        resolved.Types.ShouldHaveSingleItem().Status.ShouldBe(MappedTypeStatus.NotAPropertyType);
        resolved.Converters.ShouldBeEmpty();
    }

    // A short name of a type that only a package brings is marked with the name, the type's full name and its
    // assembly.
    [Fact]
    public void Resolve_ShortNameOfATransitivePackagesType_HasItsBinding()
    {
        var type = ResolveBrought("AccountId", TransitivePackageAssemblies.Of("Brought.Client"));

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Text.ShouldBe("global::Brought.Client.AccountId");
        type.Package.ShouldBe(new PackageBinding("AccountId", "Brought.Client.AccountId", "Brought.Client"));
    }

    // The short name is the one written, without its arguments, and the full name has none either.
    [Fact]
    public void Resolve_GenericShortNameOfATransitivePackagesType_HasItsNameWithoutArguments()
    {
        var type = ResolveBrought("Range<int>", TransitivePackageAssemblies.Of("Brought.Client"));

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Package.ShouldBe(new PackageBinding("Range", "Brought.Client.Range", "Brought.Client"));
    }

    // A name whose own short name and an argument's both find a package's type is marked by its own, before its
    // arguments'.
    [Fact]
    public void Resolve_ShortNameAndItsArgumentOfTransitivePackagesTypes_HasTheNamesOwnBinding()
    {
        var type = ResolveBrought("Range<AccountId>", TransitivePackageAssemblies.Of("Brought.Client"));

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Package.ShouldBe(new PackageBinding("Range", "Brought.Client.Range", "Brought.Client"));
    }

    // A full name says which type it means, whatever assembly has it.
    [Fact]
    public void Resolve_FullNameOfATransitivePackagesType_HasNoBinding()
    {
        var type = ResolveBrought("Brought.Client.AccountId", TransitivePackageAssemblies.Of("Brought.Client"));

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Package.ShouldBeNull();
    }

    // The same library, which the build does not name: a reference of the project's own.
    [Fact]
    public void Resolve_ShortNameOfADirectReferencesType_HasNoBinding()
    {
        var type = ResolveBrought("AccountId", TransitivePackageAssemblies.None);

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Package.ShouldBeNull();
    }

    // A short name inside a full name's arguments is marked, rather than the type around it.
    [Fact]
    public void Resolve_ShortNameAsATypeArgument_HasTheArgumentsBinding()
    {
        var type = ResolveBrought(
            "System.Collections.Generic.List<AccountId>",
            TransitivePackageAssemblies.Of("Brought.Client")
        );

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Package.ShouldBe(new PackageBinding("AccountId", "Brought.Client.AccountId", "Brought.Client"));
    }

    // An assembly's name is matched ignoring case, and the binding has the assembly's own spelling.
    [Fact]
    public void Resolve_AssemblyNameInAnotherCase_HasItsBinding()
    {
        var type = ResolveBrought("AccountId", TransitivePackageAssemblies.Of("brought.client"));

        type.Package.ShouldBe(new PackageBinding("AccountId", "Brought.Client.AccountId", "Brought.Client"));
    }

    // A name that no type has, not even of the framework, as System.Reflection.Missing would be.
    [Fact]
    public void Resolve_ShortNameNotFound_HasNoBinding()
    {
        var type = ResolveBrought("AccountKey", TransitivePackageAssemblies.Of("Brought.Client"));

        type.Status.ShouldBe(MappedTypeStatus.NotFound);
        type.Package.ShouldBeNull();
    }

    // A keyword as a type argument is the type it names: no other type of the name beside it, as the constraint of
    // PairBox<T, U> asks, where U must be a T.
    [Theory]
    [InlineData("bool", "Boolean")]
    [InlineData("byte", "Byte")]
    [InlineData("sbyte", "SByte")]
    [InlineData("short", "Int16")]
    [InlineData("ushort", "UInt16")]
    [InlineData("int", "Int32")]
    [InlineData("uint", "UInt32")]
    [InlineData("long", "Int64")]
    [InlineData("ulong", "UInt64")]
    [InlineData("nint", "IntPtr")]
    [InlineData("nuint", "UIntPtr")]
    [InlineData("char", "Char")]
    [InlineData("float", "Single")]
    [InlineData("double", "Double")]
    [InlineData("decimal", "Decimal")]
    [InlineData("string", "String")]
    [InlineData("object", "Object")]
    public void Resolve_KeywordAsATypeArgument_IsTheTypeItNames(string keyword, string typeName)
    {
        var name = $"global::MyApp.PairBox<global::System.{typeName}, {keyword}>";

        CompilerReports(name).ShouldBeEmpty();
        ResolvedStatusOf(name).ShouldBe(MappedTypeStatus.Found);
    }

    // The same, where the keyword is not the type the constraint asks for.
    [Theory]
    [InlineData("nint", "UIntPtr")]
    [InlineData("nuint", "IntPtr")]
    public void Resolve_KeywordAsATypeArgumentOfAnotherType_IsNotAPropertyType(string keyword, string typeName)
    {
        var name = $"global::MyApp.PairBox<global::System.{typeName}, {keyword}>";

        CompilerReports(name).ShouldNotBeEmpty();
        ResolvedStatusOf(name).ShouldBe(MappedTypeStatus.NotAPropertyType);
    }

    // The ids of the warnings of one name are the name's own: nothing of the name before it.
    [Fact]
    public void Resolve_NameAfterOneWithWarnings_HasNoneOfItsWarnings()
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of("global::MyApp.OldThing", "global::MyApp.UserId", "int"),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        types
            .Select(static type => type.WarningIds)
            .ShouldBe([TestSidecars.Of("CS0612", "CS0618"), NoWarnings, NoWarnings]);
    }

    // A name that is written in full is given back as it was written, with no short name to write in full.
    [Theory]
    [InlineData("global::System.Collections.Generic.Dictionary<int,string>")]
    [InlineData("System.Collections.Generic.List<int>")]
    [InlineData("global::System.Collections.Generic.Dictionary<int,global::MyApp.Box<string>>")]
    public void Resolve_NameWithNoShortName_KeepsItsTextAsWritten(string name)
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        var type = types.ShouldHaveSingleItem();
        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Text.ShouldBe(name);
    }

    // Each short name in a name is written in full, and the rest of the name keeps its parts and arguments, the whole
    // written as generated code writes a type, with global:: and a space after each comma: the arguments before the
    // first short name too, those of the parts around, and a part with none.
    [Theory]
    [InlineData("AccountId", "global::Brought.Client.AccountId")]
    [InlineData("Range<AccountId>", "global::Brought.Client.Range<global::Brought.Client.AccountId>")]
    [InlineData(
        "System.Collections.Generic.Dictionary<int,AccountId>",
        "global::System.Collections.Generic.Dictionary<int, global::Brought.Client.AccountId>"
    )]
    [InlineData(
        "System.Collections.Generic.Dictionary<AccountId, int>",
        "global::System.Collections.Generic.Dictionary<global::Brought.Client.AccountId, int>"
    )]
    [InlineData(
        "System.Collections.Generic.Dictionary<AccountId, Range<int>>",
        "global::System.Collections.Generic.Dictionary<global::Brought.Client.AccountId, "
            + "global::Brought.Client.Range<int>>"
    )]
    [InlineData(
        "System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<AccountId>>",
        "global::System.Collections.Generic.Dictionary<int, "
            + "global::System.Collections.Generic.List<global::Brought.Client.AccountId>>"
    )]
    [InlineData(
        "global::Brought.Client.Outer<int>.Inner<AccountId>",
        "global::Brought.Client.Outer<int>.Inner<global::Brought.Client.AccountId>"
    )]
    [InlineData(
        "global::Brought.Client.Outer<AccountId>.Inner<int>",
        "global::Brought.Client.Outer<global::Brought.Client.AccountId>.Inner<int>"
    )]
    [InlineData(
        "global::Brought.Client.Outer<AccountId>.Inner<AccountId>",
        "global::Brought.Client.Outer<global::Brought.Client.AccountId>.Inner<global::Brought.Client.AccountId>"
    )]
    [InlineData(
        "global::Brought.Client.Outer<int>.Inner<Range<AccountId>>",
        "global::Brought.Client.Outer<int>.Inner<global::Brought.Client.Range<global::Brought.Client.AccountId>>"
    )]
    public void Resolve_NameWithShortNames_IsWrittenInFull(string name, string written)
    {
        var type = ResolveBrought(name, TransitivePackageAssemblies.None);

        type.Status.ShouldBe(MappedTypeStatus.Found);
        type.Text.ShouldBe(written);
    }

    // The binding of a name is its first short name's, and the arguments after it add none.
    [Fact]
    public void Resolve_ShortNamesAsTypeArguments_HaveTheFirstBinding()
    {
        var type = ResolveBrought(
            "System.Collections.Generic.Dictionary<AccountId, Range<int>>",
            TransitivePackageAssemblies.Of("Brought.Client")
        );

        type.Package.ShouldBe(new PackageBinding("AccountId", "Brought.Client.AccountId", "Brought.Client"));
    }

    [Fact]
    public void Resolve_ShortNameThatSeveralTypesAnswer_GivesTheirFullNamesInOrdinalOrder()
    {
        var type = ResolveAmbiguous("Widget");

        type.Status.ShouldBe(MappedTypeStatus.Ambiguous);
        type.Candidates.ShouldBe(TestSidecars.Of("Zed.Widget", "global::Widget"));
    }

    // The candidates are those of the first short name that is ambiguous, not of a later one.
    [Fact]
    public void Resolve_TwoAmbiguousShortNamesAsArguments_GivesTheFirstsCandidates()
    {
        var type = ResolveAmbiguous("System.Collections.Generic.Dictionary<Gadget, Widget>");

        type.Status.ShouldBe(MappedTypeStatus.Ambiguous);
        type.Candidates.ShouldBe(TestSidecars.Of("One.Gadget", "Two.Gadget"));
    }

    // Candidates are for an ambiguous name alone: a name that fails first in the order of the statuses has none.
    [Fact]
    public void Resolve_NotFoundShortNameBesideAnAmbiguousOne_HasNoCandidates()
    {
        var type = ResolveAmbiguous("System.Collections.Generic.Dictionary<NoSuchType, Widget>");

        type.Status.ShouldBe(MappedTypeStatus.NotFound);
        type.Candidates.ShouldBe(NoCandidates);
    }

    [Fact]
    public void Find_NameNotResolved_GivesNull()
    {
        var types = MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of("int"),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types;

        MappedTypeResolver.Find(types, "long").ShouldBeNull();
        MappedTypeResolver.Find(EquatableArray<MappedType>.Empty, "int").ShouldBeNull();
    }

    // The errors and warnings that the compiler gives for a property of the type, as a model declares one.
    private static string[] CompilerReports(string name)
    {
        var tree = CSharpSyntaxTree.ParseText(
            $$"""
            #nullable enable
            namespace Check;

            /// <summary>A model.</summary>
            public sealed class Model
            {
                /// <summary>A column.</summary>
                public {{name}} Value { get; init; } = default!;
            }
            """,
            GeneratorHarness.ParseOptions,
            "/app/Check.cs",
            cancellationToken: TestContext.Current.CancellationToken
        );
        var compilation = Project.Value.AddSyntaxTrees(tree);

        return
        [
            .. compilation
                .GetSemanticModel(tree)
                .GetDiagnostics(cancellationToken: TestContext.Current.CancellationToken)
                .Where(static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
                .Select(static diagnostic => diagnostic.ToString()),
        ];
    }

    // The two converters of Lib.Email, in the order of ConverterSet: by argument, then by return type.
    private static readonly Converter[] EmailConverters =
    [
        new(
            "global::Lib.Email.To",
            "Lib.Email.To(Lib.Email)",
            "global::Lib.Email",
            true,
            "string",
            false,
            NoWarnings,
            null,
            ConverterOrigin.MappedType,
            null
        ),
        new(
            "global::Lib.Email.From",
            "Lib.Email.From(string)",
            "string",
            false,
            "global::Lib.Email",
            true,
            NoWarnings,
            null,
            ConverterOrigin.MappedType,
            null
        ),
    ];

    // A library whose type Hidden has an internal converter, and which shows its internals to the assembly named, with
    // a project of the default assembly name, TestAssembly, that references it.
    private static ResolvedTypes ResolveHidden(string internalsVisibleTo)
    {
        var library = GeneratorHarness.CreateReference(
            OutputKind.Sql,
            "TestedLib",
            $$"""
            [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("{{internalsVisibleTo}}")]

            namespace TestedLib
            {
                public sealed class Hidden
                {
                    [SqlSource.SqlSourceConverter]
                    internal static Hidden From(string v) => new();
                }
            }
            """
        );
        var project = GeneratorHarness.CreateCompilation(
            [new SourceFile("/app/SqlSourceGenerateAttribute.g.cs", AttributeSource.Text)],
            references: [library]
        );
        return MappedTypeResolver.Resolve(
            project,
            TestSidecars.Of("global::TestedLib.Hidden"),
            TransitivePackageAssemblies.None,
            TestContext.Current.CancellationToken
        );
    }

    // The record of the one name in the project that references Brought.Client, whose package assemblies are these.
    private static MappedType ResolveBrought(string name, TransitivePackageAssemblies packageAssemblies) =>
        MappedTypeResolver
            .Resolve(
                BroughtProject.Value,
                TestSidecars.Of(name),
                packageAssemblies,
                TestContext.Current.CancellationToken
            )
            .Types.ShouldHaveSingleItem();

    // The record of the one name in the project whose short names are ambiguous.
    private static MappedType ResolveAmbiguous(string name) =>
        MappedTypeResolver
            .Resolve(
                AmbiguousProject.Value,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types.ShouldHaveSingleItem();

    // The status the resolver gives the one name.
    private static MappedTypeStatus ResolvedStatusOf(string name) =>
        MappedTypeResolver
            .Resolve(
                Project.Value,
                TestSidecars.Of(name),
                TransitivePackageAssemblies.None,
                TestContext.Current.CancellationToken
            )
            .Types.ShouldHaveSingleItem()
            .Status;
}
