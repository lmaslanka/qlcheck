// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// An expression whose bytes are the same on every run: a constant, a UTF-8 literal, an array, `stackalloc` or
// collection whose elements are all constants, `new byte[n]` or `stackalloc byte[n]` (all zeros), or
// Encoding.X.GetBytes, Convert.FromBase64String or Convert.FromHexString of a constant string.
internal static class FixedBytes
{
    private const string EncodingType = "System.Text.Encoding";

    private const string ConvertType = "System.Convert";

    private const string GetBytesMethod = "GetBytes";

    private static readonly HashSet<string> ConvertDecoders = new(StringComparer.Ordinal) { "FromBase64String", "FromHexString" };

    // Calls that give a view of the same memory, so a write through the view writes the variable (plan 35 D3).
    private static readonly HashSet<string> ViewMethods = new(StringComparer.Ordinal) { "AsSpan", "AsMemory", "Slice" };

    public static bool Is(SemanticModel model, ExpressionSyntax expression) =>
        IsConstant(model, expression) || expression switch
        {
            ArrayCreationExpressionSyntax array => array.Initializer is null || AllConstant(model, array.Initializer),
            ImplicitArrayCreationExpressionSyntax array => AllConstant(model, array.Initializer),
            StackAllocArrayCreationExpressionSyntax stack => stack.Initializer is null || AllConstant(model, stack.Initializer),
            ImplicitStackAllocArrayCreationExpressionSyntax stack => AllConstant(model, stack.Initializer),
            InitializerExpressionSyntax initializer => AllConstant(model, initializer),
            CollectionExpressionSyntax collection => collection.Elements.All(element =>
                element is ExpressionElementSyntax item && IsConstant(model, item.Expression)),
            InvocationExpressionSyntax invocation => DecodesConstant(model, invocation),
            _ => false,
        };

    // The value holds the same bytes on every run (`Is`), directly or through one local, or one static readonly field
    // with an initializer, that nothing else in the file writes or passes on (plans 15 and 32). `sinks` are the values
    // the calling row judges: passing the variable to one of them is not passing it on. A sink written as a view
    // (`x.AsSpan()`, `x[..12]`) is judged as `x`.
    public static bool IsFixedValue(WalkContext ctx, ExpressionSyntax sink, IReadOnlySet<ExpressionSyntax> sinks)
    {
        var value = Underlying(sink);
        if (Is(ctx.Model, value))
        {
            return true;
        }

        var symbol = Symbols.SymbolOf(ctx, value);
        if (symbol is not (ILocalSymbol or IFieldSymbol { IsStatic: true, IsReadOnly: true })
            || symbol.DeclaringSyntaxReferences is not [var reference]
            || reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var initializer }
            || IsWrittenOrPassedOn(ctx, symbol, sinks))
        {
            return false;
        }

        var model = ctx.Model.Compilation.GetSemanticModel(initializer.SyntaxTree);
        return Is(model, initializer);
    }

    // The value is one readonly field, static or not, with an initializer (any: typically random bytes), that nothing
    // else in the file writes or passes on: generated once, it holds the same bytes for every use while the object or
    // the process lives (plan 35 D5). A sink written as a view is judged as its field.
    public static bool IsSetOnce(WalkContext ctx, ExpressionSyntax sink, IReadOnlySet<ExpressionSyntax> sinks) =>
        Symbols.SymbolOf(ctx, Underlying(sink)) is IFieldSymbol { IsReadOnly: true } field
        && field.DeclaringSyntaxReferences is [var reference]
        && reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: not null }
        && !IsWrittenOrPassedOn(ctx, field, sinks);

    // The value is a local or parameter made before the loop around its call and given to that call on every pass
    // (plan 41 D5, D6): declared outside the loop's repeated part (a `for` initializer is outside, a `foreach` variable
    // is not), never stored in another variable or view in the file (writes through it would not be seen), not
    // written or passed on in the repeated part, and the call's receiver, a local, parameter or field, is neither
    // declared nor assigned there (a cipher made per pass may bring a new key).
    public static bool IsReusedInLoop(WalkContext ctx, ExpressionSyntax sink, IReadOnlySet<ExpressionSyntax> sinks)
    {
        if (sink.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
            || StmtFacts.EnclosingLoop(call) is not { } loop
            || MadeBefore(ctx, sink, loop) is not { } symbol)
        {
            return false;
        }

        var repeated = StmtFacts.RepeatedParts(loop);
        return !repeated.Any(part => IsWrittenOrPassedOn(ctx, symbol, sinks, part)) && !IsReceiverMadeIn(ctx, call, loop, repeated);
    }

    // The local or parameter the sink is (or views), declared outside the loop and never stored in another variable.
    private static ISymbol? MadeBefore(WalkContext ctx, ExpressionSyntax sink, StatementSyntax loop)
    {
        var symbol = Underlying(sink) is IdentifierNameSyntax name ? Symbols.SymbolOf(ctx, name) : null;
        if (symbol is not (ILocalSymbol or IParameterSymbol))
        {
            return null;
        }

        return IsDeclaredIn(symbol, loop) || IsAliased(ctx, symbol) ? null : symbol;
    }

    // A local declared inside the loop, other than in a `for` initializer.
    private static bool IsDeclaredIn(ISymbol symbol, StatementSyntax loop) =>
        symbol is ILocalSymbol
        && symbol.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == loop.SyntaxTree
            && loop.Span.Contains(reference.Span)
            && !(loop is ForStatementSyntax { Declaration: { } declaration } && declaration.Span.Contains(reference.Span)));

    // The variable, or a view of it, initializes or is assigned to another variable.
    private static bool IsAliased(WalkContext ctx, ISymbol symbol) =>
        References(ctx, symbol, ctx.Tree.GetRoot()).Any(reference => reference.Parent switch
        {
            EqualsValueClauseSyntax => true,
            AssignmentExpressionSyntax assignment => assignment.Right == reference,
            _ => false,
        });

    // The receiver of the call is not a local, parameter or field, or is one declared or assigned in the repeated part.
    private static bool IsReceiverMadeIn(WalkContext ctx, InvocationExpressionSyntax call, StatementSyntax loop, IReadOnlyList<SyntaxNode> repeated)
    {
        if (call.Expression is not MemberAccessExpressionSyntax { Expression: var receiver }
            || receiver is not (IdentifierNameSyntax or MemberAccessExpressionSyntax)
            || Symbols.SymbolOf(ctx, receiver) is not { } symbol
            || symbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol))
        {
            return true;
        }

        return IsDeclaredIn(symbol, loop)
            || repeated.Any(part => part.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>()
                .Any(assignment => SymbolEqualityComparer.Default.Equals(Symbols.SymbolOf(ctx, assignment.Left), symbol)));
    }

    // A reference in this file, other than a sink, that assigns the variable or one of its elements, increments or
    // decrements an element (`nonce[11]++`, `++nonce[^1]`: a counter, plan 41 D7), passes it to a call that may fill
    // it, or stores it (or a view of it) in another variable, whose writes this test cannot see
    // (`var s = iv.AsSpan(); Fill(s);`). With a scope, only references inside it count.
    private static bool IsWrittenOrPassedOn(WalkContext ctx, ISymbol symbol, IReadOnlySet<ExpressionSyntax> sinks, SyntaxNode? scope = null) =>
        References(ctx, symbol, scope ?? ctx.Tree.GetRoot())
            .Any(reference => reference.Parent switch
            {
                ArgumentSyntax argument => !sinks.Contains(argument.Expression),
                AssignmentExpressionSyntax assignment => assignment.Left == reference || !sinks.Contains(reference),
                EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax } => true,
                ElementAccessExpressionSyntax access => IsElementWrite(access),
                _ => false,
            });

    // Each reference to the symbol inside the node, as its outermost expression (`Outermost`).
    private static IEnumerable<ExpressionSyntax> References(WalkContext ctx, ISymbol symbol, SyntaxNode scope) =>
        scope.DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == symbol.Name
                && SymbolEqualityComparer.Default.Equals(Symbols.SymbolOf(ctx, name), symbol))
            .Select(Outermost);

    private static bool IsElementWrite(ElementAccessExpressionSyntax access) =>
        access.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == access,
            PostfixUnaryExpressionSyntax postfix => IsStep(postfix.Kind()),
            PrefixUnaryExpressionSyntax prefix => IsStep(prefix.Kind()),
            _ => false,
        };

    private static bool IsStep(SyntaxKind kind) =>
        kind is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression
            or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression;

    // `C.Field` for the `Field` in it, and any view taken of that (`x.AsSpan(4)`, `x[..4]`), so its parent is the
    // argument or assignment.
    private static ExpressionSyntax Outermost(IdentifierNameSyntax name)
    {
        ExpressionSyntax reference = name.Parent is MemberAccessExpressionSyntax member && member.Name == name ? member : name;
        while (ViewTaken(reference) is { } view)
        {
            reference = view;
        }

        return reference;
    }

    // The view expression whose viewed value is the reference: `x.AsSpan(...)` for `x`, through the member access.
    private static ExpressionSyntax? ViewTaken(ExpressionSyntax reference)
    {
        if (reference.Parent is ElementAccessExpressionSyntax access && ViewedBy(access) == reference)
        {
            return access;
        }

        return reference.Parent?.Parent is InvocationExpressionSyntax call && ViewedBy(call) == reference ? call : null;
    }

    // The value a view looks at, through any number of views: `x` for `x.AsSpan(4)[..8]`.
    public static ExpressionSyntax Underlying(ExpressionSyntax expression)
    {
        while (ViewedBy(expression) is { } viewed)
        {
            expression = viewed;
        }

        return expression;
    }

    // The value a view expression looks at: `x` in `x.AsSpan(...)`, `x.AsMemory(...)`, `x.Slice(...)` and `x[a..b]`.
    private static ExpressionSyntax? ViewedBy(ExpressionSyntax expression) =>
        expression switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } when ViewMethods.Contains(member.Name.Identifier.ValueText) => member.Expression,
            ElementAccessExpressionSyntax { ArgumentList.Arguments: [{ Expression: RangeExpressionSyntax }] } access => access.Expression,
            _ => null,
        };

    private static bool IsConstant(SemanticModel model, ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.Utf8StringLiteralExpression) || model.GetConstantValue(expression) is { HasValue: true, Value: not null };

    private static bool AllConstant(SemanticModel model, InitializerExpressionSyntax initializer) =>
        initializer.Expressions.All(item => IsConstant(model, item));

    private static bool DecodesConstant(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method
            || invocation.ArgumentList.Arguments is not [var argument]
            || model.GetConstantValue(argument.Expression).Value is not string)
        {
            return false;
        }

        return method.Name == GetBytesMethod
            ? Symbols.Is(method.ContainingType, EncodingType)
            : ConvertDecoders.Contains(method.Name) && Symbols.QualifiedName(method.ContainingType) == ConvertType;
    }
}
