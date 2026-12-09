// Copyright (c) qlcheck contributors.
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// field-used-as-local (plan 39, Sonar S1450): a private instance field that never carries a value from one call to the
// next, because every member that names it writes it before reading it. Per member, `Liveness` tracks the field of
// `this`: it must not be live at entry, not live right after a barrier (a call, non-auto property, delegate or local
// function on `this`, `this` handed out, `await`, `yield return`; D2), and no store to it may be dead (D5: a signal or a
// keep-alive). Every reference must be a plain `this` use inside a body with a graph, outside lambdas, local
// functions, queries, handlers and `finally`, and never by reference. Fields that carry lifetime (delegates,
// disposables, `GCHandle`; D6) and types whose fields something else reads (records, structs, `[Serializable]`,
// `[StructLayout]`, a `DebuggerDisplay` naming the field, EF Core entities, a part beside Razor markup; D7) are
// skipped, as are static fields (D4) and generated files. Test files are included.
internal static class FieldUsedAsLocalPattern
{
    private const int NamedMembers = 3;

    private const string DisposableName = "System.IDisposable";

    private const string AsyncDisposableName = "System.IAsyncDisposable";

    private const string GCHandleName = "System.Runtime.InteropServices.GCHandle";

    private const string StructLayoutName = "System.Runtime.InteropServices.StructLayoutAttribute";

    private const string DebuggerDisplayName = "System.Diagnostics.DebuggerDisplayAttribute";

    private static readonly string[] MarkupSuffixes = [".razor.cs", ".cshtml.cs"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.FieldDeclaration))
        {
            var declaration = (FieldDeclarationSyntax)node;
            if (declaration.AttributeLists.Count > 0)
            {
                continue;
            }

            foreach (var variable in declaration.Declaration.Variables)
            {
                if (ctx.Model.GetDeclaredSymbol(variable) is IFieldSymbol field && IsCandidate(ctx.Model.Compilation, field)
                    && LocalIn(ctx, field) is { Count: > 0 } members)
                {
                    ctx.Report(id, variable.Identifier, $"Every use is a local in {List(members)}.");
                }
            }
        }
    }

    private static bool IsCandidate(Compilation compilation, IFieldSymbol field) =>
        field is { DeclaredAccessibility: Accessibility.Private, IsStatic: false, IsConst: false, IsVolatile: false, IsFixedSizeBuffer: false }
        && field.GetAttributes().IsEmpty
        && !CarriesLifetime(field.Type)
        && field.ContainingType is { TypeKind: TypeKind.Class, IsRecord: false } type
        && !FieldsReadElsewhere(compilation, type, field.Name);

    // D6: a delegate handed to native code, a timer or watcher, a pinned handle must outlive the call that made it.
    private static bool CarriesLifetime(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Delegate
        || Symbols.Is(type, DisposableName)
        || Symbols.Is(type, AsyncDisposableName)
        || Symbols.QualifiedName(type) == GCHandleName;

    // D7: serializers, layout, the debugger, EF Core and Razor markup read fields the type's code does not name.
    private static bool FieldsReadElsewhere(Compilation compilation, INamedTypeSymbol type, string name) =>
        type.IsSerializable
        || type.GetAttributes().Any(attribute => attribute.AttributeClass is { } kind
            && (Symbols.QualifiedName(kind) == StructLayoutName || (Symbols.QualifiedName(kind) == DebuggerDisplayName && Displays(attribute, name))))
        || EntityTypes.IsEntity(compilation, type)
        || type.DeclaringSyntaxReferences.Any(part => Array.Exists(MarkupSuffixes, suffix => part.SyntaxTree.FilePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)));

    // The attribute's text names the field in braces: `{_f}`, `{_f,nq}`, `{_f.Length}`.
    private static bool Displays(AttributeData attribute, string name) =>
        attribute.ConstructorArguments.Concat(attribute.NamedArguments.Select(argument => argument.Value))
            .Any(argument => argument.Value is string text && Regex.IsMatch(text, $@"\{{\s*{Regex.Escape(name)}(?![\p{{L}}\p{{Nd}}_])"));

    // The members, in source order, in which the field is only a local; empty when any reference or member keeps it.
    private static List<string> LocalIn(WalkContext ctx, IFieldSymbol field)
    {
        var references = MemberReferences.Of(field, ctx.Model.Compilation, ctx.Model).Where(reference => reference.Kind != MemberReferenceKind.NameOf).ToList();
        if (references.TrueForAll(reference => reference.Kind == MemberReferenceKind.Write))
        {
            return [];
        }

        var bodies = new List<(SyntaxNode Body, SemanticModel Model)>();
        foreach (var reference in references)
        {
            if (!IsPlainUse(reference) || reference.Name.Ancestors().FirstOrDefault(BodyGraphs.IsBody) is not { } body)
            {
                return [];
            }

            if (!bodies.Exists(known => known.Body == body))
            {
                bodies.Add((body, reference.Model));
            }
        }

        foreach (var (body, model) in bodies)
        {
            if (BodyGraphs.Create(body, model) is not { } graph || !IsLocal(graph, field, model))
            {
                return [];
            }
        }

        return [.. bodies.Select(known => MemberName(known.Body)).Distinct(StringComparer.Ordinal)];
    }

    // A read or simple store of the field of `this`, where the graph shows it, and never by reference.
    private static bool IsPlainUse(MemberReference reference)
    {
        var name = reference.Name;
        SyntaxNode target = name.Parent is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member && member.Name == name ? member : name;
        return reference.Kind is not (MemberReferenceKind.Out or MemberReferenceKind.Ref)
            && !Liveness.IsOpaque(name)
            && target.Parent is not ArgumentSyntax { RefKindKeyword.RawKind: not (int)SyntaxKind.None }
            && !target.Ancestors().Any(ancestor => ancestor is RefExpressionSyntax || ancestor.IsKind(SyntaxKind.AddressOfExpression))
            && reference.Model.GetOperation(target) is IFieldReferenceOperation { Instance: var instance } && IsThis(instance);
    }

    // D2, D3, D5: not live at entry, not live after a barrier, every store read.
    private static bool IsLocal(BodyGraph body, IFieldSymbol field, SemanticModel model)
    {
        var tracked = field.OriginalDefinition;
        var result = Liveness.Analyze(
            body.Graph,
            fields: candidate => SymbolEqualityComparer.Default.Equals(candidate, tracked),
            barrier: operation => IsBarrier(operation, field.ContainingType, model));
        return !result.LiveIn[0].Contains(tracked)
            && !result.CrossBarrier.Contains(tracked)
            && !result.DeadStores.Any(store => store.Target is not (ILocalReferenceOperation or IParameterReferenceOperation));
    }

    // Where another member of the type may run and write the field (D2).
    private static bool IsBarrier(IOperation operation, INamedTypeSymbol type, SemanticModel model) =>
        operation switch
        {
            IInvocationOperation call => IsThis(call.Instance) || HandsOutThis(call.Arguments) || CallsDelegate(call) || CallsLocalFunctionOnThis(call, type, model),
            IObjectCreationOperation creation => HandsOutThis(creation.Arguments),
            IPropertyReferenceOperation property => IsThis(property.Instance) && !IsPlainAutoProperty(property.Property),
            IFlowAnonymousFunctionOperation function => ReachesThis(function.Syntax, type, model),
            IDelegateCreationOperation { Target: IMethodReferenceOperation reference } => IsThis(reference.Instance),
            IAwaitOperation => true,
            IReturnOperation { Kind: OperationKind.YieldReturn } => true,
            _ => false,
        };

    private static bool IsThis(IOperation? operation) =>
        operation is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance };

    private static bool HandsOutThis(IEnumerable<IArgumentOperation> arguments) =>
        arguments.Any(argument => IsThis(argument.Value is IConversionOperation conversion ? conversion.Operand : argument.Value));

    // A delegate held anywhere but a local or parameter: a field or event of the type, or a captured `?.` receiver.
    private static bool CallsDelegate(IInvocationOperation call) =>
        call.TargetMethod.MethodKind == MethodKind.DelegateInvoke && call.Instance is not (ILocalReferenceOperation or IParameterReferenceOperation);

    private static bool CallsLocalFunctionOnThis(IInvocationOperation call, INamedTypeSymbol type, SemanticModel model) =>
        call.TargetMethod is { MethodKind: MethodKind.LocalFunction, IsStatic: false } local
        && local.DeclaringSyntaxReferences.Any(part => part.SyntaxTree == model.SyntaxTree && ReachesThis(part.GetSyntax(), type, model));

    // `this`, `base`, or a simple name binding to an instance member of the type or a base.
    private static bool ReachesThis(SyntaxNode code, INamedTypeSymbol type, SemanticModel model) =>
        code.DescendantNodes().Any(node => node is ThisExpressionSyntax or BaseExpressionSyntax
            || (node is SimpleNameSyntax name && !IsQualified(name) && model.GetSymbolInfo(name).Symbol is { IsStatic: false } symbol
                && symbol.Kind is SymbolKind.Method or SymbolKind.Property or SymbolKind.Field or SymbolKind.Event
                && IsSelfOrBase(type, symbol.ContainingType)));

    private static bool IsQualified(SimpleNameSyntax name) =>
        name.Parent is MemberAccessExpressionSyntax member && member.Name == name || name.Parent is MemberBindingExpressionSyntax;

    private static bool IsSelfOrBase(INamedTypeSymbol type, INamedTypeSymbol? candidate)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, candidate?.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    // A source auto-property no override can replace: reading or setting it runs no code of the type.
    private static bool IsPlainAutoProperty(IPropertySymbol property) =>
        property is { IsVirtual: false, IsAbstract: false, IsOverride: false, DeclaringSyntaxReferences.Length: > 0 } && DataTypes.IsAutoProperty(property);

    private static string MemberName(SyntaxNode body) =>
        body switch
        {
            MethodDeclarationSyntax method => method.Identifier.ValueText,
            ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
            DestructorDeclarationSyntax destructor => $"~{destructor.Identifier.ValueText}",
            OperatorDeclarationSyntax @operator => $"operator {@operator.OperatorToken.ValueText}",
            ConversionOperatorDeclarationSyntax conversion => $"operator {conversion.Type}",
            AccessorDeclarationSyntax { Parent.Parent: BasePropertyDeclarationSyntax owner } => MemberName(owner),
            PropertyDeclarationSyntax property => property.Identifier.ValueText,
            EventDeclarationSyntax @event => @event.Identifier.ValueText,
            IndexerDeclarationSyntax => "this[]",
            _ => body.ToString(),
        };

    // "`A`", "`A` and `B`", "`A`, `B` and `C`", "`A`, `B`, `C` and 2 more".
    private static string List(List<string> members)
    {
        var named = members.Take(NamedMembers).Select(member => $"`{member}`").ToList();
        var rest = members.Count - named.Count;
        if (rest > 0)
        {
            return $"{string.Join(", ", named)} and {rest} more";
        }

        return named.Count == 1 ? named[0] : $"{string.Join(", ", named[..^1])} and {named[^1]}";
    }
}
