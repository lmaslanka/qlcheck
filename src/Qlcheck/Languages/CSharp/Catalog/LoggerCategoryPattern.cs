// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// logger-generic-matches-type (plan 26, logger-matches-type folded in): a logger whose category is not the innermost
// type that uses it (D3), a base class or interface included. Injection: an `ILogger<T>` parameter of an instance
// constructor or a primary constructor. Creation: `LoggerFactoryExtensions.CreateLogger<T>()` or
// `CreateLogger(typeof(T))`, or a static `GetLogger` whose one parameter is a `Type` (log4net, Common.Logging; D2),
// whose value is a field or property initializer of the containing type or is assigned (`=`, `??=`) to one of its
// fields or properties (D1); string categories are not judged (D6). `T` is compared by `OriginalDefinition`; a type
// parameter or an error type is skipped. Test files (D5) and generated files are skipped. Finding on the type syntax naming `T`; replacement the
// containing type's name with its type parameters as declared (D4); the detail names both types.
internal static class LoggerCategoryPattern
{
    private const string GenericLogger = "Microsoft.Extensions.Logging.ILogger`1";

    private const string FactoryExtensions = "Microsoft.Extensions.Logging.LoggerFactoryExtensions";

    private const string CreateLogger = "CreateLogger";

    private const string GetLogger = "GetLogger";

    private const string TypeType = "System.Type";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile || GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        Injections(ctx, id);
        Creations(ctx, id);
    }

    private static void Injections(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.Parameter))
        {
            var parameter = (ParameterSyntax)node;
            if (InjectingType(parameter) is { } owner
                && parameter.Type?.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault() is { TypeArgumentList.Arguments: [var argument] }
                && ctx.Model.GetDeclaredSymbol(parameter)?.Type is INamedTypeSymbol type
                && Symbols.QualifiedName(type) == GenericLogger)
            {
                Judge(ctx, id, owner, argument, type.TypeArguments[0]);
            }
        }
    }

    private static void Creations(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var invocation = (InvocationExpressionSyntax)node;
            if (StoringType(ctx.Model, invocation) is { } owner && Category(ctx.Model, invocation) is { } named)
            {
                Judge(ctx, id, owner, named, ctx.Model.GetTypeInfo(named).Type);
            }
        }
    }

    // The type syntax naming the category of a logger creation, or null.
    private static TypeSyntax? Category(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
        {
            return null;
        }

        var original = method.ReducedFrom ?? method;
        if (method.Name == CreateLogger && Symbols.QualifiedName(original.ContainingType) == FactoryExtensions)
        {
            return method.IsGenericMethod ? TypeArgument(invocation) : TypeOfArgument(invocation);
        }

        return method is { Name: GetLogger, IsStatic: true, Parameters: [{ Type: { } parameter }] } && Symbols.QualifiedName(parameter) == TypeType
            ? TypeOfArgument(invocation)
            : null;
    }

    private static TypeSyntax? TypeArgument(InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax { TypeArgumentList.Arguments: [var argument] } } ? argument : null;

    private static TypeSyntax? TypeOfArgument(InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments is [.., { Expression: TypeOfExpressionSyntax type }] ? type.Type : null;

    // The innermost type declaration, when the created logger is stored in one of its own fields or properties.
    private static TypeDeclarationSyntax? StoringType(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        var owner = invocation.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        var stored = invocation.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax } } => true,
            EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax } => true,
            AssignmentExpressionSyntax assignment when assignment.Right == invocation
                && assignment.Kind() is SyntaxKind.SimpleAssignmentExpression or SyntaxKind.CoalesceAssignmentExpression =>
                IsOwnMember(model, assignment.Left, owner),
            _ => false,
        };
        return stored ? owner : null;
    }

    private static bool IsOwnMember(SemanticModel model, ExpressionSyntax target, TypeDeclarationSyntax? owner) =>
        owner is not null
        && model.GetSymbolInfo(target).Symbol is (IFieldSymbol or IPropertySymbol) and { } member
        && SymbolEqualityComparer.Default.Equals(member.ContainingType, model.GetDeclaredSymbol(owner));

    // The type whose instance constructor or primary constructor declares the parameter.
    private static TypeDeclarationSyntax? InjectingType(ParameterSyntax parameter) =>
        parameter.Parent?.Parent switch
        {
            ConstructorDeclarationSyntax constructor when !constructor.Modifiers.Any(SyntaxKind.StaticKeyword) => constructor.Parent as TypeDeclarationSyntax,
            TypeDeclarationSyntax primary => primary,
            _ => null,
        };

    private static void Judge(WalkContext ctx, string id, TypeDeclarationSyntax owner, TypeSyntax named, ITypeSymbol? category)
    {
        if (category is null or ITypeParameterSymbol || category.TypeKind == TypeKind.Error
            || ctx.Model.GetDeclaredSymbol(owner) is not { } containing
            || SymbolEqualityComparer.Default.Equals(category.OriginalDefinition, containing.OriginalDefinition))
        {
            return;
        }

        var replacement = $"{owner.Identifier.ValueText}{owner.TypeParameterList}";
        var detail = $"Category `{category.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}`, used in `{replacement}`.";
        ctx.ReportCustom(id, named, $"{ctx.Message(id)} {detail}", replacement);
    }
}
