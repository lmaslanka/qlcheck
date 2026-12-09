// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrict-cors on a `CorsPolicy` built by hand (plan 37, D7), by symbol: "*" added to its `Origins` (an `Add` call on
// the property, or an element of an `Origins = { ... }` initializer) as the only origin that object gets in the
// function, and `IsOriginAllowed` set to an always-true lambda. With `SupportsCredentials` set to the constant `true`
// on the same object ("*" among other origins allows nothing extra, so it is not judged), "*" gets the message that
// the policy throws on every request, the always-true check the credentials message. Finding on the "*" or the
// `IsOriginAllowed` assignment.
internal static class CorsPolicyObjects
{
    private const string PolicyType = "Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicy";

    private const string OriginsProperty = "Origins";

    private const string IsOriginAllowedProperty = "IsOriginAllowed";

    private const string SupportsCredentialsProperty = "SupportsCredentials";

    private const string AddMethod = "Add";

    private const string AnyOrigin = "*";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var creation in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)).OfType<BaseObjectCreationExpressionSyntax>())
        {
            if (Symbols.Is(ctx.Model.GetTypeInfo(creation).Type, PolicyType))
            {
                ReportCreation(ctx, id, creation);
            }
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (OriginsAdd(ctx.Model, invocation) is { } receiver && Initializing(ctx.Model, receiver) is null)
            {
                var function = ObjectSetup.Function(invocation);
                ReportAnyOrigin(ctx, id, AddedOrigins(ctx.Model, receiver, function).ToList(), ObjectSetup.Members(ctx.Model, receiver, function));
            }
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is MemberAccessExpressionSyntax { Expression: var receiver } && IsPolicyProperty(ctx.Model, assignment.Left, IsOriginAllowedProperty) && Initializing(ctx.Model, receiver) is null)
            {
                ReportAlwaysTrue(ctx, id, assignment, ObjectSetup.Members(ctx.Model, receiver, ObjectSetup.Function(assignment)));
            }
        }
    }

    // The origins and the check a creation sets, with what is set through the local it initializes.
    private static void ReportCreation(WalkContext ctx, string id, BaseObjectCreationExpressionSyntax creation)
    {
        var members = ObjectSetup.Members(ctx.Model, creation);
        var origins = members.Where(member => member is { Name: OriginsProperty, Value: InitializerExpressionSyntax })
            .SelectMany(member => ((InitializerExpressionSyntax)member.Value).Expressions)
            .ToList();
        if (Local(ctx.Model, creation) is { } local)
        {
            origins.AddRange(AddedOrigins(ctx.Model, local, ObjectSetup.Function(creation)));
        }

        ReportAnyOrigin(ctx, id, origins, members);
        foreach (var assignment in creation.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [])
        {
            if (assignment.Left is IdentifierNameSyntax { Identifier.ValueText: IsOriginAllowedProperty })
            {
                ReportAlwaysTrue(ctx, id, assignment, members);
            }
        }

        if (Local(ctx.Model, creation) is { } named)
        {
            foreach (var assignment in ObjectSetup.Function(creation).DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: IsOriginAllowedProperty, Expression: var receiver }
                    && ctx.Model.GetSymbolInfo(receiver).Symbol is ILocalSymbol other
                    && SymbolEqualityComparer.Default.Equals(other, named))
                {
                    ReportAlwaysTrue(ctx, id, assignment, members);
                }
            }
        }
    }

    // "*" as the only origin; with one origin there is one `Add` call or element, so it is reported once.
    private static void ReportAnyOrigin(WalkContext ctx, string id, List<ExpressionSyntax> origins, IReadOnlyList<(string Name, ExpressionSyntax Value)> members)
    {
        if (origins is not [var only] || ctx.Model.GetConstantValue(only) is not { HasValue: true, Value: AnyOrigin })
        {
            return;
        }

        Report(ctx, id, only, members, CorsPattern.PolicyThrowsMessage);
    }

    private static void ReportAlwaysTrue(WalkContext ctx, string id, AssignmentExpressionSyntax assignment, IReadOnlyList<(string Name, ExpressionSyntax Value)> members)
    {
        if (CorsPattern.AlwaysTrue(ctx.Model, assignment.Right))
        {
            Report(ctx, id, assignment, members, CorsPattern.CredentialsMessage);
        }
    }

    private static void Report(WalkContext ctx, string id, SyntaxNode node, IReadOnlyList<(string Name, ExpressionSyntax Value)> members, string credentialsMessage)
    {
        if (members.Any(member => member.Name == SupportsCredentialsProperty && ctx.Model.GetConstantValue(member.Value) is { HasValue: true, Value: true }))
        {
            ctx.ReportCustom(id, node, credentialsMessage);
            return;
        }

        ctx.Report(id, node);
    }

    // The origins added with `receiver.Origins.Add(...)` in the function.
    private static IEnumerable<ExpressionSyntax> AddedOrigins(SemanticModel model, ExpressionSyntax receiver, SyntaxNode function) =>
        function.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(invocation => OriginsAdd(model, invocation) is { } other && ObjectSetup.IsSameReceiver(model, other, receiver))
            .Select(invocation => invocation.ArgumentList.Arguments[0].Expression);

    private static IEnumerable<ExpressionSyntax> AddedOrigins(SemanticModel model, ILocalSymbol local, SyntaxNode function) =>
        function.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(invocation => OriginsAdd(model, invocation) is { } receiver && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, local))
            .Select(invocation => invocation.ArgumentList.Arguments[0].Expression);

    // The policy of a `policy.Origins.Add(origin)` call.
    private static ExpressionSyntax? OriginsAdd(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation is { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: AddMethod, Expression: MemberAccessExpressionSyntax { Expression: var receiver } origins }, ArgumentList.Arguments.Count: 1 }
        && IsPolicyProperty(model, origins, OriginsProperty)
            ? receiver
            : null;

    private static bool IsPolicyProperty(SemanticModel model, ExpressionSyntax expression, string name) =>
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol { ContainingType: var type } property && property.Name == name && Symbols.Is(type, PolicyType);

    // The creation a local receiver was initialized with, which the creation's own pass judges.
    private static BaseObjectCreationExpressionSyntax? Initializing(SemanticModel model, ExpressionSyntax receiver) =>
        model.GetSymbolInfo(receiver).Symbol is ILocalSymbol { DeclaringSyntaxReferences: [var reference] }
        && reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: BaseObjectCreationExpressionSyntax creation }
            ? creation
            : null;

    private static ILocalSymbol? Local(SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        creation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } ? model.GetDeclaredSymbol(declarator) as ILocalSymbol : null;
}
