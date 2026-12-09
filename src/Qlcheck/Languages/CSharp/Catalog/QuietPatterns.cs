// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class QuietPatterns
{
    private const string ObjectName = "object";

    private const string ZeroText = "0";

    private const string ThisCall = "(this)";

    private const string ListName = "List";

    private const string HashSetName = "HashSet";

    private const string DictionaryName = "Dictionary";

    private const string ArraySuffix = "[]";

    private const string Shift32 = "32";

    private const string Shift64 = "64";

    private const string FunctionAttribute = "FunctionName";

    private const int MinReturns = 2;

    private const string EqualsName = "Equals";

    private const string HashName = "GetHashCode";

    public static void ModuloEquals(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.EqualsExpression, IsModulo);

    public static void AssignInExpr(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.SimpleAssignmentExpression, AssignNotStatement);

    public static void CompareThenAssign(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.IfStatement, ChecksThenAssigns);

    public static void DoublePrefix(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.LogicalNotExpression, NestedNot);

    public static void FakeOperator(WalkContext ctx, string id) =>
        FlagTokens(ctx, id, PlusAfterEquals);

    public static void NewHides(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.MethodDeclaration, HasNew);

    public static void EmptyCatch(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.CatchClause, CatchEmpty);

    public static void IncrementArg(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.PostIncrementExpression, InsideCall);

    public static void NullAndIs(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.LogicalAndExpression, NullAndType);

    public static void GenericNull(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.EqualsExpression, GenericComparedToNull);

    public static void UncheckedBlock(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.UncheckedStatement, static _ => true);

    public static void ExtendsObject(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ClassDeclaration, BaseIsObject);

    public static void EmptyCtor(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ConstructorDeclaration, CtorEmpty);

    public static void ZeroInit(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.EqualsValueClause, InitsZero);

    public static void ConsecutiveReturn(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.Block, TwoReturns);

    public static void RefParam(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.Parameter, HasRef);

    public static void ReturnUsing(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ReturnStatement))
        {
            if (node is ReturnStatementSyntax statement && ReturnsUsingResource(ctx, statement))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void ThisEscapes(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ConstructorDeclaration, PassesThis);

    public static void ThrowFinally(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.FinallyClause, ContainsThrow);

    public static void ThrowGetter(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.GetAccessorDeclaration, ContainsThrow);

    public static void ThrowEquals(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.MethodDeclaration, EqualsThrows);

    public static void UselessBit(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.BitwiseAndExpression, SameSides);

    public static void UselessCompare(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.LessThanOrEqualExpression, SameSides);

    public static void UselessIncrement(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.SimpleAssignmentExpression, AssignsIncrement);

    public static void VirtualEvent(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.EventFieldDeclaration, HasVirtual);

    public static void TwoVars(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.VariableDeclaration, ManyVariables);

    public static void OperatorNoName(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.OperatorDeclaration, static _ => true);

    public static void OptionalNotPassed(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ConstructorDeclaration, BaseSkipsOptional);

    public static void ReadonlyAssign(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression))
        {
            if (node is AssignmentExpressionSyntax assignment && AssignsReadonlyValueMember(ctx, assignment))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void ReadonlyMutable(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.FieldDeclaration, ReadonlyList);

    public static void ReturnsNullArray(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ReturnStatement, ReturnsNull);

    public static void PrivateUnsealed(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.ClassDeclaration, PrivateNotSealed);

    public static void ShiftFar(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.LeftShiftExpression, ShiftByLarge);

    public static void ShiftNonInt(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.RightShiftExpression, ShiftByName);

    public static void BitAndBool(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.BitwiseAndExpression, node => BoolOperands(ctx, node));

    public static void AzureState(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.FieldDeclaration, FunctionHasField);

    public static void StaticOrder(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.FieldDeclaration))
        {
            foreach (var read in LaterStaticReads(ctx, node))
            {
                ctx.Report(id, read);
            }
        }
    }

    public static void LocalCouldBeConst(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.LocalDeclarationStatement, LiteralNeverWritten);

    public static void InvariantParam(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.TypeParameter, UnusedTypeParam);

    public static void StaticReadonlyLiteral(WalkContext ctx, string id) =>
        Flag(ctx, id, SyntaxKind.FieldDeclaration, StaticReadonlyWithLiteral);

    private static void Flag(WalkContext ctx, string id, SyntaxKind kind, Func<SyntaxNode, bool> match)
    {
        foreach (var node in ctx.Nodes(kind))
        {
            if (match(node))
            {
                ctx.Report(id, node);
            }
        }
    }

    private static void FlagTokens(WalkContext ctx, string id, Func<SyntaxToken, bool> match)
    {
        foreach (var token in ctx.Tree.GetRoot().DescendantTokens())
        {
            if (match(token))
            {
                ctx.Report(id, token);
            }
        }
    }

    private static bool IsModulo(SyntaxNode node) =>
        node is BinaryExpressionSyntax binary && binary.Left.IsKind(SyntaxKind.ModuloExpression);

    private static bool AssignNotStatement(SyntaxNode node) =>
        node.Parent is not (
            ExpressionStatementSyntax
            or EqualsValueClauseSyntax
            or InitializerExpressionSyntax
            or ForStatementSyntax);

    private static bool ChecksThenAssigns(SyntaxNode node)
    {
        if (node is not IfStatementSyntax statement || statement.Condition is not BinaryExpressionSyntax binary)
        {
            return false;
        }

        if (statement.Statement is not ExpressionStatementSyntax expression)
        {
            return false;
        }

        if (expression.Expression is not AssignmentExpressionSyntax assignment)
        {
            return false;
        }

        return assignment.Left.ToString() == binary.Left.ToString()
            && assignment.Right.ToString() == binary.Right.ToString();
    }

    private static bool NestedNot(SyntaxNode node) =>
        node is PrefixUnaryExpressionSyntax prefix && prefix.Operand.IsKind(SyntaxKind.LogicalNotExpression);

    private static bool PlusAfterEquals(SyntaxToken token)
    {
        if (!token.IsKind(SyntaxKind.EqualsToken))
        {
            return false;
        }

        var next = token.GetNextToken();
        return next.IsKind(SyntaxKind.PlusToken) && next.SpanStart == token.Span.End;
    }

    private static bool HasNew(SyntaxNode node) => Shapes.HasModifier(node, SyntaxKind.NewKeyword);

    private static bool CatchEmpty(SyntaxNode node) =>
        node is CatchClauseSyntax clause && clause.Block.Statements.Count == 0;

    private static bool InsideCall(SyntaxNode node) => Shapes.Enclosing(node, SyntaxKind.InvocationExpression) is not null;

    private static bool NullAndType(SyntaxNode node)
    {
        if (node is not BinaryExpressionSyntax binary)
        {
            return false;
        }

        var equalsNull = binary.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>()
            .Any(item => item.IsKind(SyntaxKind.EqualsExpression)
                && (item.Left.IsKind(SyntaxKind.NullLiteralExpression)
                    || item.Right.IsKind(SyntaxKind.NullLiteralExpression)));
        var isType = binary.DescendantNodes().Any(item => item.IsKind(SyntaxKind.IsExpression));
        return equalsNull && isType;
    }

    private static bool GenericComparedToNull(SyntaxNode node)
    {
        if (node is not BinaryExpressionSyntax binary)
        {
            return false;
        }

        var method = Shapes.Enclosing(node, SyntaxKind.MethodDeclaration) as MethodDeclarationSyntax;
        if (method?.TypeParameterList is null)
        {
            return false;
        }

        var names = method.ParameterList.Parameters
            .Where(parameter => method.TypeParameterList.Parameters.Any(
                type => type.Identifier.Text == Names.TypeText(parameter.Type!)))
            .Select(parameter => parameter.Identifier.Text)
            .ToHashSet(StringComparer.Ordinal);
        return names.Contains(Names.Simple(binary.Left)) && binary.Right.IsKind(SyntaxKind.NullLiteralExpression);
    }

    private static bool BaseIsObject(SyntaxNode node) => TypeFacts.BaseType(node) == ObjectName;

    private static bool CtorEmpty(SyntaxNode node)
    {
        if (node is not ConstructorDeclarationSyntax ctor || !Shapes.HasModifier(ctor, SyntaxKind.PublicKeyword))
        {
            return false;
        }

        if (ctor.ParameterList.Parameters.Count > 0)
        {
            return false;
        }

        if (ctor.Initializer is not null && ctor.Initializer.ArgumentList.Arguments.Count > 0)
        {
            return false;
        }

        if (ctor.Body is null || !Shapes.IsEmptyBlock(ctor.Body))
        {
            return false;
        }

        if (Shapes.Enclosing(ctor, SyntaxKind.ClassDeclaration) is ClassDeclarationSyntax type
            && type.Members.OfType<ConstructorDeclarationSyntax>().Count(other => !Shapes.HasModifier(other, SyntaxKind.StaticKeyword)) > 1)
        {
            return false;
        }

        return true;
    }

    private static bool InitsZero(SyntaxNode node)
    {
        if (node is not EqualsValueClauseSyntax clause)
        {
            return false;
        }

        if (clause.Value is not LiteralExpressionSyntax literal || literal.Token.ValueText != ZeroText)
        {
            return false;
        }

        var member = Shapes.Enclosing(node, SyntaxKind.FieldDeclaration);
        return member is not null && !Shapes.HasModifier(member, SyntaxKind.ConstKeyword);
    }

    private static bool TwoReturns(SyntaxNode node)
    {
        if (node is not BlockSyntax block || block.Statements.Count < MinReturns)
        {
            return false;
        }

        for (var i = 1; i < block.Statements.Count; i++)
        {
            if (block.Statements[i] is ReturnStatementSyntax && block.Statements[i - 1] is ReturnStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasRef(SyntaxNode node) =>
        node is ParameterSyntax parameter && parameter.Modifiers.Any(SyntaxKind.RefKeyword);

    private const string DisposableInterfaceName = "IDisposable";

    private static bool ReturnsUsingResource(WalkContext ctx, ReturnStatementSyntax statement)
    {
        if (statement.Expression is null)
        {
            return false;
        }

        if (Shapes.Enclosing(statement, SyntaxKind.UsingStatement) is not UsingStatementSyntax usingStatement)
        {
            return false;
        }

        var names = UsingResourceNames(usingStatement);
        if (names.Count == 0 || !ReturnReferencesName(statement.Expression, names))
        {
            return false;
        }

        return Symbols.Implements(Symbols.TypeOf(ctx, statement.Expression), DisposableInterfaceName);
    }

    private static IReadOnlyCollection<string> UsingResourceNames(UsingStatementSyntax usingStatement)
    {
        if (usingStatement.Declaration is not null)
        {
            return usingStatement.Declaration.Variables.Select(variable => variable.Identifier.Text).ToList();
        }

        if (usingStatement.Expression is IdentifierNameSyntax identifier)
        {
            return [identifier.Identifier.Text];
        }

        return [];
    }

    private static bool ReturnReferencesName(ExpressionSyntax expression, IReadOnlyCollection<string> names) =>
        expression switch
        {
            IdentifierNameSyntax identifier => names.Contains(identifier.Identifier.Text),
            MemberAccessExpressionSyntax member => ReturnReferencesName(member.Expression, names),
            _ => false,
        };

    private static bool PassesThis(SyntaxNode node) => node.ToString().Contains(ThisCall, StringComparison.Ordinal);

    private static bool ContainsThrow(SyntaxNode node) =>
        node.DescendantNodes().Any(child => child.IsKind(SyntaxKind.ThrowStatement));

    private static bool EqualsThrows(SyntaxNode node) =>
        Names.Declared(node) is EqualsName or HashName && ContainsThrow(node);

    private static bool SameSides(SyntaxNode node) =>
        node is BinaryExpressionSyntax binary && binary.Left.ToString() == binary.Right.ToString();

    private static bool AssignsIncrement(SyntaxNode node)
    {
        if (node is not AssignmentExpressionSyntax assignment)
        {
            return false;
        }

        return assignment.Right.IsKind(SyntaxKind.PostIncrementExpression)
            && assignment.Right.ToString().StartsWith(assignment.Left.ToString(), StringComparison.Ordinal);
    }

    private static bool HasVirtual(SyntaxNode node) => Shapes.HasModifier(node, SyntaxKind.VirtualKeyword);

    private static bool ManyVariables(SyntaxNode node) =>
        node is VariableDeclarationSyntax declaration && declaration.Variables.Count > 1;

    private static bool BaseSkipsOptional(SyntaxNode node)
    {
        if (node is not ConstructorDeclarationSyntax ctor || ctor.Initializer is null)
        {
            return false;
        }

        return ctor.ParameterList.Parameters.Any(parameter => parameter.Default is not null)
            && ctor.Initializer.ArgumentList.Arguments.Count < ctor.ParameterList.Parameters.Count;
    }

    private static bool AssignsReadonlyValueMember(WalkContext ctx, AssignmentExpressionSyntax assignment)
    {
        if (assignment.Left is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        if (Symbols.SymbolOf(ctx, member.Expression) is not IFieldSymbol field || !field.IsReadOnly)
        {
            return false;
        }

        // A readonly field whose type is not provably a reference type (a value type, or a type
        // parameter not constrained to `class`/a reference type) makes the compiler take a
        // defensive copy before calling a member on it, so a write through it is silently lost.
        return !field.Type.IsReferenceType;
    }

    private static bool ReadonlyList(SyntaxNode node)
    {
        if (!Shapes.HasModifier(node, SyntaxKind.ReadOnlyKeyword) || Shapes.HasModifier(node, SyntaxKind.PrivateKeyword))
        {
            return false;
        }

        if (node is not FieldDeclarationSyntax member)
        {
            return false;
        }

        var name = Names.TypeText(member.Declaration.Type);
        return name is ListName or HashSetName or DictionaryName;
    }

    private static bool ReturnsNull(SyntaxNode node) =>
        node is ReturnStatementSyntax statement && statement.Expression is not null
        && statement.Expression.IsKind(SyntaxKind.NullLiteralExpression)
        && Shapes.Enclosing(node, SyntaxKind.MethodDeclaration) is MethodDeclarationSyntax method
        && method.ReturnType.ToString().Contains(ArraySuffix, StringComparison.Ordinal);

    // A static class cannot be sealed and an abstract one exists to be derived. A private class is
    // derived from only inside its containing type, so a base list there naming it rules it out; a
    // partial containing type may hold that base list in a file this walk does not see.
    private static bool PrivateNotSealed(SyntaxNode node) =>
        node is ClassDeclarationSyntax type
        && Shapes.HasModifier(node, SyntaxKind.PrivateKeyword)
        && !Shapes.HasModifier(node, SyntaxKind.SealedKeyword)
        && !Shapes.HasModifier(node, SyntaxKind.StaticKeyword)
        && !Shapes.HasModifier(node, SyntaxKind.AbstractKeyword)
        && type.Parent is TypeDeclarationSyntax container
        && !type.Ancestors().OfType<TypeDeclarationSyntax>().Any(outer => Shapes.HasModifier(outer, SyntaxKind.PartialKeyword))
        && !container.DescendantNodes().OfType<BaseTypeSyntax>().Any(baseType => NamesType(baseType.Type, type.Identifier.ValueText));

    private static bool NamesType(TypeSyntax name, string identifier) => name switch
    {
        QualifiedNameSyntax qualified => NamesType(qualified.Right, identifier),
        AliasQualifiedNameSyntax alias => NamesType(alias.Name, identifier),
        SimpleNameSyntax simple => simple.Identifier.ValueText == identifier,
        _ => false,
    };

    private static bool ShiftByLarge(SyntaxNode node) =>
        node is BinaryExpressionSyntax binary
        && binary.Right is LiteralExpressionSyntax literal
        && literal.Token.ValueText is Shift32 or Shift64;

    private static bool ShiftByName(SyntaxNode node) =>
        node is BinaryExpressionSyntax binary && binary.Right is IdentifierNameSyntax;

    // `a & b` on two bool variables, where `&&` would skip b. On integers and flags enums `&` is
    // the point.
    private static bool BoolOperands(WalkContext ctx, SyntaxNode node) =>
        node is BinaryExpressionSyntax binary
        && binary.Left.IsKind(SyntaxKind.IdentifierName)
        && binary.Right.IsKind(SyntaxKind.IdentifierName)
        && ctx.Model.GetTypeInfo(binary).Type?.SpecialType == SpecialType.System_Boolean;

    private static bool FunctionHasField(SyntaxNode node)
    {
        var type = Shapes.Enclosing(node, SyntaxKind.ClassDeclaration);
        return type is not null && IsAzureFunctionType(type);
    }

    private const string IsolatedFunctionAttribute = "Function";

    public static bool IsAzureFunctionType(SyntaxNode type) =>
        type.DescendantNodes().OfType<AttributeSyntax>()
            .Any(attribute => Names.Attribute(attribute) is FunctionAttribute or IsolatedFunctionAttribute);

    public static bool IsAzureFunctionMember(SyntaxNode node)
    {
        var type = Shapes.Enclosing(node, SyntaxKind.ClassDeclaration);
        return type is not null && IsAzureFunctionType(type);
    }

    // Reads, in a static field's initializer, of a static non-const field of the same class declared
    // later in the same declaration: they see its default value (plan 09). Lambdas run later and are
    // skipped; constants have no initialisation order.
    private static IEnumerable<IdentifierNameSyntax> LaterStaticReads(WalkContext ctx, SyntaxNode node)
    {
        if (node is not FieldDeclarationSyntax { Parent: ClassDeclarationSyntax type } field
            || !Shapes.HasModifier(field, SyntaxKind.StaticKeyword)
            || Shapes.HasModifier(field, SyntaxKind.ConstKeyword))
        {
            yield break;
        }

        foreach (var variable in field.Declaration.Variables)
        {
            var reads = variable.Initializer?.Value
                .DescendantNodesAndSelf(child => child is not AnonymousFunctionExpressionSyntax)
                .OfType<IdentifierNameSyntax>() ?? [];
            foreach (var read in reads.Where(read => IsDeclaredLater(ctx, read, type, variable)))
            {
                yield return read;
            }
        }
    }

    // A static non-const field of `type` declared in this declaration after `variable`.
    private static bool IsDeclaredLater(WalkContext ctx, IdentifierNameSyntax read, ClassDeclarationSyntax type, VariableDeclaratorSyntax variable) =>
        ctx.Model.GetSymbolInfo(read).Symbol is IFieldSymbol { IsStatic: true, IsConst: false } target
        && SymbolEqualityComparer.Default.Equals(target.ContainingType, ctx.Model.GetDeclaredSymbol(type))
        && target.DeclaringSyntaxReferences.Any(reference => IsAfter(reference, type, variable));

    private static bool IsAfter(SyntaxReference reference, ClassDeclarationSyntax type, VariableDeclaratorSyntax variable) =>
        reference.SyntaxTree == type.SyntaxTree && type.Span.Contains(reference.Span) && reference.Span.Start > variable.SpanStart;

    private static bool LiteralNeverWritten(SyntaxNode node)
    {
        if (node is not LocalDeclarationStatementSyntax local || Shapes.HasModifier(local, SyntaxKind.ConstKeyword))
        {
            return false;
        }

        var variable = local.Declaration.Variables[0];
        if (variable.Initializer?.Value is not LiteralExpressionSyntax)
        {
            return false;
        }

        var method = Shapes.Enclosing(node, SyntaxKind.MethodDeclaration);
        if (method is null)
        {
            return false;
        }

        var name = variable.Identifier.Text;
        return !method.DescendantNodes().Any(child => IsWriteTo(child, name));
    }

    private static bool IsWriteTo(SyntaxNode node, string name) => node switch
    {
        AssignmentExpressionSyntax assignment => Names.Simple(assignment.Left) == name,
        PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax => node.ToString().Contains(name, StringComparison.Ordinal),
        ArgumentSyntax argument => IsRefOrOutWrite(argument, name),
        _ => false,
    };

    private static bool IsRefOrOutWrite(ArgumentSyntax argument, string name)
    {
        var isRefOrOut = argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword)
            || argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword);
        return isRefOrOut && Names.Simple(argument.Expression) == name;
    }

    private static bool UnusedTypeParam(SyntaxNode node)
    {
        if (node is not TypeParameterSyntax parameter)
        {
            return false;
        }

        var parent = parameter.Parent?.Parent;
        if (parent is null)
        {
            return false;
        }

        var name = parameter.Identifier.Text;
        var uses = parent.DescendantTokens().Count(token => token.Text == name);
        return uses == 1;
    }

    private static bool StaticReadonlyWithLiteral(SyntaxNode node)
    {
        if (!Shapes.HasModifier(node, SyntaxKind.StaticKeyword) || !Shapes.HasModifier(node, SyntaxKind.ReadOnlyKeyword))
        {
            return false;
        }

        if (node is not FieldDeclarationSyntax member)
        {
            return false;
        }

        return member.Declaration.Variables.Any(variable => variable.Initializer?.Value is LiteralExpressionSyntax);
    }
}
