// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class SymbolPatterns
{
    private const string MinMethodName = "Min";

    private const string MaxMethodName = "Max";

    private const string HashSetTypeName = "HashSet";

    private const string SortedSetTypeName = "SortedSet";

    private const string SetInterfaceName = "ISet";

    private const string ReadOnlySetInterfaceName = "IReadOnlySet";

    private static readonly HashSet<string> MinMaxMethods = new(StringComparer.Ordinal) { MinMethodName, MaxMethodName };

    private static readonly HashSet<string> SetTypeNames = new(StringComparer.Ordinal)
    {
        HashSetTypeName, SortedSetTypeName, SetInterfaceName, ReadOnlySetInterfaceName,
    };

    public static void SetMinMax(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || !MinMaxMethods.Contains(member.Name.Identifier.Text)
                || invocation.ArgumentList.Arguments.Count != 0)
            {
                continue;
            }

            if (IsSetType(Symbols.TypeOf(ctx, member.Expression)))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private static bool IsSetType(ITypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SetTypeNames.Contains(current.Name))
            {
                return true;
            }
        }

        return type is not null && type.AllInterfaces.Any(item => SetTypeNames.Contains(item.Name));
    }

    private const string JwtSecurityTokenHandlerTypeName = "JwtSecurityTokenHandler";

    private const string JwtSecurityTokenTypeName = "JwtSecurityToken";

    private const string SigningCredentialsTypeName = "SigningCredentials";

    private static readonly HashSet<string> JwtSigningTypeNames = new(StringComparer.Ordinal)
    {
        JwtSecurityTokenHandlerTypeName, JwtSecurityTokenTypeName, SigningCredentialsTypeName,
    };

    public static void JwtSigning(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation)
            {
                continue;
            }

            var symbol = Symbols.SymbolOf(ctx, invocation.Expression);
            if (symbol?.ContainingType is { } type && JwtSigningTypeNames.Contains(type.Name))
            {
                ctx.Report(id, invocation);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression))
        {
            if (node is ObjectCreationExpressionSyntax creation && JwtSigningTypeNames.Contains(Names.Creation(creation)))
            {
                ctx.Report(id, creation);
            }
        }
    }

    private static void ReportCallsNamed(
        WalkContext ctx,
        string id,
        string methodName,
        Func<INamedTypeSymbol, bool> containingTypeMatches)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax invocation && Symbols.IsCallNamed(ctx, invocation, methodName, containingTypeMatches))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string ExitMethodName = "Exit";

    private const string EnvironmentTypeName = "Environment";

    public static void NoExit(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, ExitMethodName, type => type.Name == EnvironmentTypeName);

    private const string StartMethodName = "Start";

    private const string ProcessTypeName = "Process";

    public static void NoPathResolution(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, StartMethodName, type => type.Name == ProcessTypeName);

    private const string SuspendMethodName = "Suspend";

    private const string ThreadTypeName = "Thread";

    public static void NoThreadSuspend(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, SuspendMethodName, type => type.Name == ThreadTypeName);

    private const string LoadFromMethodName = "LoadFrom";

    private const string AssemblyTypeName = "Assembly";

    public static void PreferAssemblyLoad(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, LoadFromMethodName, type => type.Name == AssemblyTypeName);

    private const string LaunchMethodName = "Launch";

    private const string DebuggerTypeName = "Debugger";

    public static void NoDebugInProduction(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, LaunchMethodName, type => type.Name == DebuggerTypeName);

    private const string CreateClientMethodName = "CreateClient";

    private const string HttpClientFactoryInterfaceName = "IHttpClientFactory";

    public static void HttpClientFactoryCreate(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, CreateClientMethodName, type => Symbols.Implements(type, HttpClientFactoryInterfaceName));

    private const string OkMethodName = "Ok";

    private const string ControllerBaseTypeName = "ControllerBase";

    private const string ControllerTypeName = "Controller";

    public static void ProducesResponseType(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, OkMethodName, type => type.Name is ControllerBaseTypeName or ControllerTypeName);

    private const string NextMethodName = "Next";

    private const string RandomTypeName = "Random";

    public static void UnpredictableRandom(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, NextMethodName, type => Symbols.DerivesFrom(type, RandomTypeName));

    private const string GetTypeMethodName = "GetType";

    public static void NoInterfaceCast(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Name.Identifier.Text != GetTypeMethodName
                || invocation.ArgumentList.Arguments.Count != 0)
            {
                continue;
            }

            if (Symbols.TypeOf(ctx, member.Expression) is { TypeKind: TypeKind.Interface })
            {
                ctx.Report(id, invocation);
            }
        }
    }

    public static void SimplifyTypeCheck(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.EqualsExpression).Concat(ctx.Nodes(SyntaxKind.NotEqualsExpression)))
        {
            if (node is not BinaryExpressionSyntax comparison)
            {
                continue;
            }

            if (IsGetTypeCall(comparison.Left) && comparison.Right is TypeOfExpressionSyntax
                || IsGetTypeCall(comparison.Right) && comparison.Left is TypeOfExpressionSyntax)
            {
                ctx.Report(id, comparison);
            }
        }
    }

    private static bool IsGetTypeCall(ExpressionSyntax expression) =>
        expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
        && member.Name.Identifier.Text == GetTypeMethodName
        && invocation.ArgumentList.Arguments.Count == 0;

    private const string ReferenceEqualsMethodName = "ReferenceEquals";

    public static void NoReferenceEqualsValue(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || Names.Invocation(invocation) != ReferenceEqualsMethodName
                || invocation.ArgumentList.Arguments.Count == 0)
            {
                continue;
            }

            var hasValueTypeArgument = invocation.ArgumentList.Arguments
                .Any(argument => Symbols.TypeOf(ctx, argument.Expression) is { IsValueType: true });
            if (hasValueTypeArgument)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string HasValueMemberName = "HasValue";

    public static void RedundantNullableCompare(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression))
        {
            if (node is not MemberAccessExpressionSyntax member || !IsNullableHasValue(ctx, member))
            {
                continue;
            }

            if (member.Parent is not BinaryExpressionSyntax comparison || !IsEqualityComparison(comparison))
            {
                continue;
            }

            var other = comparison.Left == member ? comparison.Right : comparison.Left;
            if (other.IsKind(SyntaxKind.TrueLiteralExpression) || other.IsKind(SyntaxKind.FalseLiteralExpression))
            {
                ctx.Report(id, comparison);
            }
        }
    }

    private static bool IsNullableHasValue(WalkContext ctx, MemberAccessExpressionSyntax member) =>
        member.Name.Identifier.Text == HasValueMemberName
        && Symbols.TypeOf(ctx, member.Expression)?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    private static bool IsEqualityComparison(BinaryExpressionSyntax comparison) =>
        comparison.IsKind(SyntaxKind.EqualsExpression) || comparison.IsKind(SyntaxKind.NotEqualsExpression);

    private const string TypeTypeCheckName = "Type";

    private const string SystemNamespaceName = "System";

    public static void NoTypeOnType(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Name.Identifier.Text != GetTypeMethodName)
            {
                continue;
            }

            var type = Symbols.TypeOf(ctx, member.Expression);
            if (type?.Name == TypeTypeCheckName && type.ContainingNamespace?.ToDisplayString() == SystemNamespaceName)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string ToLowerMethodName = "ToLower";

    public static void NormalizeUppercase(WalkContext ctx, string id) => ReportStringToLower(ctx, id);

    public static void StringCulture(WalkContext ctx, string id) => ReportStringToLower(ctx, id);

    private static void ReportStringToLower(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Name.Identifier.Text != ToLowerMethodName)
            {
                continue;
            }

            if (Symbols.TypeOf(ctx, member.Expression)?.SpecialType == SpecialType.System_String)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string CastMethodName = "Cast";

    private const string EnumerableTypeName = "Enumerable";

    public static void NoExplicitForeachCast(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ForEachStatement))
        {
            if (node is not ForEachStatementSyntax foreachStatement
                || foreachStatement.Expression is not InvocationExpressionSyntax invocation
                || Names.Invocation(invocation) != CastMethodName)
            {
                continue;
            }

            var symbol = Symbols.SymbolOf(ctx, invocation.Expression);
            if (symbol?.ContainingType?.Name == EnumerableTypeName)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string SumMethodName = "Sum";

    public static void SumOverflowCheck(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation || Names.Invocation(invocation) != SumMethodName)
            {
                continue;
            }

            var symbol = Symbols.SymbolOf(ctx, invocation.Expression);
            if (symbol?.ContainingType?.Name != EnumerableTypeName)
            {
                continue;
            }

            if (invocation.Ancestors().Any(ancestor => ancestor.IsKind(SyntaxKind.UncheckedStatement) || ancestor.IsKind(SyntaxKind.UncheckedExpression)))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string AsTaskMethodName = "AsTask";

    private const string ValueTaskTypeName = "ValueTask";

    public static void ConsumeValueTask(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Name.Identifier.Text != AsTaskMethodName)
            {
                continue;
            }

            if (Symbols.TypeOf(ctx, member.Expression)?.Name == ValueTaskTypeName)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string GetResultMethodName = "GetResult";

    private const string TaskAwaiterTypeName = "TaskAwaiter";

    public static void NoBlockingAsync(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, GetResultMethodName, type => type.Name == TaskAwaiterTypeName);

    private const string TaskQualifiedName = "System.Threading.Tasks.Task";

    private const string ResultTaskQualifiedName = "System.Threading.Tasks.Task`1";

    private const string ResultPropertyName = "Result";

    private static readonly string[] BlockingTaskMethods = ["Wait", "WaitAll", "WaitAny"];

    // A blocking wait on a task inside an Azure Function class (plan 34, D1-D2): `Wait`, `Task.WaitAll`/`WaitAny`
    // and `Task<T>.Result`, resolved by symbol. Elsewhere blocking is plan 31's `prefer-awaitable`, and
    // `GetAwaiter().GetResult()` is `no-blocking-async` everywhere.
    public static void NoBlockingAsyncFunction(WalkContext ctx, string id)
    {
        var waits = ctx.Nodes(SyntaxKind.InvocationExpression).Where(node => IsBlockingTaskCall(ctx, node));
        var results = ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).Where(node => IsTaskResult(ctx, node));
        foreach (var node in waits.Concat(results).Where(QuietPatterns.IsAzureFunctionMember))
        {
            ctx.Report(id, node);
        }
    }

    private static bool IsBlockingTaskCall(WalkContext ctx, SyntaxNode invocation) =>
        ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
        && BlockingTaskMethods.Contains(method.Name, StringComparer.Ordinal)
        && Symbols.Is(method.ContainingType, TaskQualifiedName);

    private static bool IsTaskResult(WalkContext ctx, SyntaxNode access) =>
        access is MemberAccessExpressionSyntax { Name.Identifier.Text: ResultPropertyName }
        && ctx.Model.GetSymbolInfo(access).Symbol is IPropertySymbol property
        && Symbols.Is(property.ContainingType, ResultTaskQualifiedName);

    private const string SendAsyncMethodName = "SendAsync";

    private const string HttpClientTypeName = "HttpClient";

    public static void ReuseClient(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax invocation
                && Symbols.IsCallNamed(ctx, invocation, SendAsyncMethodName, type => type.Name == HttpClientTypeName)
                && QuietPatterns.IsAzureFunctionMember(invocation))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string GetFieldMethodName = "GetField";

    private const string NonPublicMemberName = "NonPublic";

    public static void NoReflectionAccessibility(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || !Symbols.IsCallNamed(ctx, invocation, GetFieldMethodName, type => type.Name == TypeTypeCheckName))
            {
                continue;
            }

            var referencesNonPublic = invocation.ArgumentList.Arguments.Any(argument =>
                argument.Expression.DescendantNodesAndSelf()
                    .OfType<MemberAccessExpressionSyntax>()
                    .Any(member => member.Name.Identifier.Text == NonPublicMemberName));
            if (referencesNonPublic)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string ReadMethodName = "Read";

    public static void CheckStreamRead(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Name.Identifier.Text != ReadMethodName
                || !Symbols.DerivesFrom(Symbols.TypeOf(ctx, member.Expression), StreamTypeName))
            {
                continue;
            }

            if (invocation.Parent is ExpressionStatementSyntax)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string StreamTypeName = "Stream";

    private const string ValueMemberName = "Value";

    public static void NoEmptyNullableAccess(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression))
        {
            if (node is not MemberAccessExpressionSyntax member || member.Name.Identifier.Text != ValueMemberName)
            {
                continue;
            }

            if (Symbols.TypeOf(ctx, member.Expression)?.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
            {
                continue;
            }

            if (!IsGuardedNullableAccess(member))
            {
                ctx.Report(id, member);
            }
        }
    }

    private static bool IsGuardedNullableAccess(MemberAccessExpressionSyntax member)
    {
        var baseText = member.Expression.ToString();
        SyntaxNode child = member;
        for (var parent = member.Parent; parent is not null; child = parent, parent = parent.Parent)
        {
            var guarded = parent switch
            {
                ConditionalExpressionSyntax conditional when child == conditional.WhenTrue =>
                    IsNullGuard(conditional.Condition.ToString(), baseText),
                ConditionalExpressionSyntax conditional when child == conditional.WhenFalse =>
                    IsNullDenial(conditional.Condition.ToString(), baseText),
                IfStatementSyntax ifStatement when child == ifStatement.Statement =>
                    IsNullGuard(ifStatement.Condition.ToString(), baseText),
                IfStatementSyntax ifStatement when child == ifStatement.Else =>
                    IsNullDenial(ifStatement.Condition.ToString(), baseText),
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } andExpr when child == andExpr.Right =>
                    IsNullGuard(andExpr.Left.ToString(), baseText),
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalOrExpression } orExpr when child == orExpr.Right =>
                    IsNullDenial(orExpr.Left.ToString(), baseText),
                _ => false,
            };

            if (guarded)
            {
                return true;
            }
        }

        return IsGuardedByPrecedingStatement(member, baseText);
    }

    private static bool IsGuardedByPrecedingStatement(MemberAccessExpressionSyntax member, string baseText)
    {
        var statement = member.Ancestors().OfType<StatementSyntax>().FirstOrDefault(s => s.Parent is BlockSyntax);
        if (statement is null || statement.Parent is not BlockSyntax block)
        {
            return false;
        }

        var index = block.Statements.IndexOf(statement);
        for (var i = 0; i < index; i++)
        {
            if (block.Statements[i] is IfStatementSyntax ifStatement
                && IsNullDenial(ifStatement.Condition.ToString(), baseText)
                && AlwaysExits(ifStatement.Statement))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AlwaysExits(StatementSyntax statement) =>
        statement switch
        {
            BlockSyntax block => block.Statements.Count > 0 && AlwaysExits(block.Statements[^1]),
            ReturnStatementSyntax or ThrowStatementSyntax or ContinueStatementSyntax or BreakStatementSyntax => true,
            _ => false,
        };

    private static bool IsNullGuard(string condition, string baseText) =>
        condition.Contains($"{baseText}.HasValue", StringComparison.Ordinal)
        || condition.Contains($"{baseText} is not null", StringComparison.Ordinal)
        || condition.Contains($"{baseText} != null", StringComparison.Ordinal);

    private static bool IsNullDenial(string condition, string baseText) =>
        condition.Contains($"{baseText} == null", StringComparison.Ordinal)
        || condition.Contains($"{baseText} is null", StringComparison.Ordinal)
        || condition.Contains($"!{baseText}.HasValue", StringComparison.Ordinal);

    private const string TraceTypeName = "System.Diagnostics.Trace";

    // WriteIf and WriteLineIf joined when no-trace-write-line-if was merged in (plan 26); Debug.Write* is compiled out
    // of release builds.
    private static readonly HashSet<string> TraceWriteMethods = new(StringComparer.Ordinal) { "Write", "WriteLine", "WriteIf", "WriteLineIf" };

    // Trace.Write, WriteLine, WriteIf or WriteLineIf, any overload, however the call names the type.
    public static void TraceWrite(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (Symbols.SymbolOf(ctx, node) is IMethodSymbol method
                && TraceWriteMethods.Contains(method.Name)
                && Symbols.QualifiedName(method.ContainingType) == TraceTypeName)
            {
                ctx.Report(id, node);
            }
        }
    }

    private const string BindMethodName = "Bind";

    private const string DirectoryEntryTypeName = "DirectoryEntry";

    private const string LdapConnectionTypeName = "LdapConnection";

    public static void LdapAuthenticated(WalkContext ctx, string id) =>
        ReportCallsNamed(ctx, id, BindMethodName, type => type.Name is DirectoryEntryTypeName or LdapConnectionTypeName);

    private const string ExportAttributeName = "Export";

    private const string PartCreationPolicyAttributeName = "PartCreationPolicy";

    private const string SharedPolicyName = "Shared";

    private static IEnumerable<AttributeSyntax> AttributesNamed(ClassDeclarationSyntax type, string name) =>
        type.AttributeLists.SelectMany(list => list.Attributes).Where(attribute => Names.Attribute(attribute) == name);

    public static void ExportImplementsContract(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            if (node is not ClassDeclarationSyntax type)
            {
                continue;
            }

            foreach (var attribute in AttributesNamed(type, ExportAttributeName))
            {
                var contractType = attribute.ArgumentList?.Arguments
                    .Select(argument => argument.Expression)
                    .OfType<TypeOfExpressionSyntax>()
                    .Select(typeOf => Names.TypeText(typeOf.Type))
                    .FirstOrDefault();
                if (contractType is null)
                {
                    continue;
                }

                var symbol = Symbols.Declared(ctx, type) as ITypeSymbol;
                if (!Symbols.Implements(symbol, contractType) && Names.Declared(type) != contractType)
                {
                    ctx.Report(id, type);
                }
            }
        }
    }

    public static void NoNewSharedPart(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression))
        {
            if (node is not ObjectCreationExpressionSyntax creation)
            {
                continue;
            }

            var declaration = (Symbols.TypeOf(ctx, creation.Type) as INamedTypeSymbol)?
                .DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax())
                .OfType<ClassDeclarationSyntax>()
                .FirstOrDefault();
            if (declaration is null
                || !AttributesNamed(declaration, ExportAttributeName).Any()
                || !AttributesNamed(declaration, PartCreationPolicyAttributeName).Any(IsSharedPolicyAttribute))
            {
                continue;
            }

            ctx.Report(id, creation);
        }
    }

    private static bool IsSharedPolicyAttribute(AttributeSyntax attribute) =>
        attribute.ArgumentList?.Arguments.Any(argument =>
            argument.ToString().Contains(SharedPolicyName, StringComparison.Ordinal)) ?? false;

    public static void PartCreationPolicyNeedsExport(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            if (node is not ClassDeclarationSyntax type || !AttributesNamed(type, PartCreationPolicyAttributeName).Any())
            {
                continue;
            }

            if (!AttributesNamed(type, ExportAttributeName).Any())
            {
                ctx.Report(id, type);
            }
        }
    }
}
