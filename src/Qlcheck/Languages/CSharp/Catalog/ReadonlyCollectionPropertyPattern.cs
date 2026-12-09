// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// readonly-collection-property (plan 25, D15, D16): a property of a mutable collection type (an array, or a type that
// is or implements `ICollection<T>` or `IList`, except the read-only wrappers and `System.Collections.Immutable` /
// `Frozen`) whose `set` accessor (not `init`) is public and visible outside the assembly, in a type that is not a data
// type (`DataTypes`) and does not implement `INotifyPropertyChanged`. Overrides and interface implementations are
// skipped: the declaration that fixes the setter is judged. Generated files are skipped. Finding on the `set`
// accessor; no replacement. Where `init` does not compile (plan 36, D7), the message offers only `private set`.
internal static class ReadonlyCollectionPropertyPattern
{
    private const string NotifyInterface = "System.ComponentModel.INotifyPropertyChanged";

    private const string BeforeInitMessage = "Do not let callers replace this collection: with a public setter any caller can swap the whole collection out from under the object. Remove the setter and initialise the collection (callers can still add and remove items), or make it `private set`.";

    private static readonly string[] MutableInterfaces = ["System.Collections.Generic.ICollection`1", "System.Collections.IList"];

    private static readonly HashSet<string> ReadOnlyWrappers = new(StringComparer.Ordinal)
    {
        "System.Collections.ObjectModel.ReadOnlyCollection`1", "System.Collections.ObjectModel.ReadOnlyDictionary`2",
        "System.Collections.ObjectModel.ReadOnlyObservableCollection`1",
    };

    private static readonly string[] ReplacedOnlyNamespaces = ["System.Collections.Immutable", "System.Collections.Frozen"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var message = CSharpFeatures.Allow(ctx, CSharpFeatures.InitAccessor) ? ctx.Message(id) : BeforeInitMessage;
        foreach (var node in ctx.Nodes(SyntaxKind.SetAccessorDeclaration))
        {
            if (node.Parent?.Parent is PropertyDeclarationSyntax declaration
                && ctx.Model.GetDeclaredSymbol(declaration) is { } property
                && IsReplaceable(property))
            {
                ctx.ReportCustom(id, node, message);
            }
        }
    }

    private static bool IsReplaceable(IPropertySymbol property) =>
        property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public } setter
        && Symbols.IsVisibleOutsideAssembly(setter)
        && IsMutable(property.Type)
        && IsJudgedHere(property);

    private static bool IsJudgedHere(IPropertySymbol property) =>
        !IsInherited(property) && !DataTypes.IsData(property.ContainingType) && !Symbols.Is(property.ContainingType, NotifyInterface);

    private static bool IsMutable(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol)
        {
            return true;
        }

        var name = Symbols.QualifiedName(type);
        return !ReadOnlyWrappers.Contains(name)
            && !Array.Exists(ReplacedOnlyNamespaces, space => name.StartsWith($"{space}.", StringComparison.Ordinal))
            && Array.Exists(MutableInterfaces, mutable => name == mutable || Symbols.Is(type, mutable));
    }

    private static bool IsInherited(IPropertySymbol property) =>
        property.IsOverride
        || !property.ExplicitInterfaceImplementations.IsEmpty
        || property.ContainingType.AllInterfaces.SelectMany(face => face.GetMembers(property.Name))
            .Any(member => SymbolEqualityComparer.Default.Equals(property.ContainingType.FindImplementationForInterfaceMember(member), property));
}
