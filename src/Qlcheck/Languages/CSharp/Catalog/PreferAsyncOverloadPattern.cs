// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-async-overload (plan 39, D8-D11; CA1849, Sonar S6966): a synchronous call, in a function whose innermost
// enclosing function is `async` and not inside a `lock` there, to a method that has an awaitable `...Async` twin among
// its overloads (`Overloads.Of`: its type, its bases for an instance method, its static class for an extension) that is
// accessible, not `[Obsolete]`, of the same static-ness and arity, takes the same parameters optionally followed by a
// `CancellationToken`, and returns `Task`/`ValueTask` for `void`, `Task<T>`/`ValueTask<T>` for `T`. Twins on other
// types are not matched (D10). Exempt (D9): in-memory receivers (`MemoryStream`, `StringReader`, `StringWriter`),
// `Console.In`/`Out`/`Error`, `XmlReader`/`XmlWriter`, EF Core's `Add`/`AddRange`, `Task` (prefer-awaitable's), and the
// sync fallback inside the twin itself or an override or implementation of it. Compilations bind against net10, so a
// platform twin newer than .NET Framework 4.5 and .NET Standard 2.0 is suggested only where every target has it (plan
// 36's convention); any other twin counts everywhere. Replacement (D11): `await` the twin, with the token in scope
// appended when the twin takes one; parenthesized unless the call is a whole initializer, argument, return value,
// arrow body or statement; none for a `?.` call.
internal static class PreferAsyncOverloadPattern
{
    private const string AsyncSuffix = "Async";

    private const string ObsoleteName = "System.ObsoleteAttribute";

    private const string TaskName = "System.Threading.Tasks.Task";

    private const string DisposeAsyncName = "DisposeAsync";

    private const string TokenSuffix = "(token)";

    private static readonly HashSet<string> Awaitables = new(StringComparer.Ordinal)
    {
        TaskName, "System.Threading.Tasks.Task`1", "System.Threading.Tasks.ValueTask", "System.Threading.Tasks.ValueTask`1",
    };

    // D9: their async methods run synchronously, or throw unless the settings ask for async.
    private static readonly string[] InMemoryReceivers = ["System.IO.MemoryStream", "System.IO.StringReader", "System.IO.StringWriter"];

    private static readonly string[] SyncOnlyTypes = ["System.Xml.XmlReader", "System.Xml.XmlWriter", TaskName];

    private static readonly HashSet<string> ConsoleStreams = new(StringComparer.Ordinal) { "In", "Out", "Error" };

    private static readonly HashSet<string> EfAdds = new(StringComparer.Ordinal) { "Add", "AddRange" };

    private static readonly string[] EfTypes = ["Microsoft.EntityFrameworkCore.DbContext", "Microsoft.EntityFrameworkCore.DbSet`1"];

    // Platform twins newer than .NET Framework 4.5 and .NET Standard 2.0, by declaring type, by type and name, and by type
    // and name for the overload that adds a token.
    private static readonly Dictionary<string, ApiAvailability> NewerTwins = new(StringComparer.Ordinal)
    {
        ["System.IO.File"] = TargetFrameworks.NetCore20,
        ["System.Xml.Linq.XDocument"] = TargetFrameworks.NetCore20,
        ["System.Xml.Linq.XElement"] = TargetFrameworks.NetCore20,
        ["System.Net.Sockets.Socket"] = TargetFrameworks.Net5,
        ["System.IO.Compression.ZipFile"] = TargetFrameworks.Net10,
        ["System.IO.Compression.ZipFileExtensions"] = TargetFrameworks.Net10,
        ["System.IO.Compression.ZipArchive"] = TargetFrameworks.Net10,
        ["System.IO.Compression.ZipArchiveEntry"] = TargetFrameworks.Net10,
        ["System.Diagnostics.Process.WaitForExitAsync"] = TargetFrameworks.Net5,
        ["System.Security.Cryptography.CryptoStream.FlushFinalBlockAsync"] = TargetFrameworks.Net6,
        ["System.Threading.CancellationTokenSource.CancelAsync"] = TargetFrameworks.Net8,
        ["System.Data.Common.DbConnection.CloseAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbConnection.BeginTransactionAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbConnection.ChangeDatabaseAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbCommand.PrepareAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbTransaction.CommitAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbTransaction.RollbackAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbDataReader.CloseAsync"] = TargetFrameworks.NetCore30Standard21,
        ["System.Data.Common.DbDataReader.GetSchemaTableAsync"] = TargetFrameworks.Net5,
        ["System.Data.Common.DbDataReader.GetColumnSchemaAsync"] = TargetFrameworks.Net5,
        [$"System.IO.TextReader.ReadLineAsync{TokenSuffix}"] = TargetFrameworks.Net7,
        [$"System.IO.TextReader.ReadToEndAsync{TokenSuffix}"] = TargetFrameworks.Net7,
        [$"System.IO.TextWriter.FlushAsync{TokenSuffix}"] = TargetFrameworks.Net8,
        [$"System.IO.Stream.CopyToAsync{TokenSuffix}"] = TargetFrameworks.NetCore21,
        [$"System.Net.Dns.GetHostEntryAsync{TokenSuffix}"] = TargetFrameworks.Net5,
        [$"System.Net.Dns.GetHostAddressesAsync{TokenSuffix}"] = TargetFrameworks.Net5,
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (!InAsyncFunction(invocation) || Synchronous(ctx.Model, invocation) is not { } method)
            {
                continue;
            }

            var token = Overloads.TokenInScope(ctx.Model, invocation);
            if (Twin(ctx, invocation, method, token is not null) is { } twin && !IsInsideTwin(ctx.Model, invocation, twin))
            {
                ctx.ReportCustom(id, invocation, $"{ctx.Message(id)} `{twin.Name}` takes the same arguments.", Replacement(invocation, method, twin, token));
            }
        }
    }

    // The innermost function is `async` and no `lock` lies between it and the call.
    private static bool InAsyncFunction(InvocationExpressionSyntax invocation) =>
        AsyncFunctions.Innermost(invocation) is { } function && AsyncFunctions.IsAsync(function) && !AsyncFunctions.InLock(invocation, function);

    // The called method, unreduced, when it is neither awaitable nor exempt.
    private static IMethodSymbol? Synchronous(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol called)
        {
            return null;
        }

        var method = (called.ReducedFrom ?? called).OriginalDefinition;
        return method.Name.EndsWith(AsyncSuffix, StringComparison.Ordinal) || IsAwaitable(method.ReturnType) || IsExempt(model, invocation, method) ? null : method;
    }

    private static bool IsAwaitable(ITypeSymbol type) =>
        type is INamedTypeSymbol named && Awaitables.Contains(Symbols.QualifiedName(named.OriginalDefinition));

    private static bool IsExempt(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (Array.Exists(SyncOnlyTypes, type => Symbols.Is(method.ContainingType, type))
            || (EfAdds.Contains(method.Name) && Array.Exists(EfTypes, type => Symbols.Is(method.ContainingType, type))))
        {
            return true;
        }

        if (invocation.Expression is not MemberAccessExpressionSyntax { Expression: var receiver })
        {
            return false;
        }

        var receiverType = model.GetTypeInfo(receiver).Type;
        return Array.Exists(InMemoryReceivers, type => Symbols.Is(receiverType, type))
            || model.GetSymbolInfo(receiver).Symbol is IPropertySymbol { ContainingType: { Name: nameof(Console), ContainingNamespace.Name: nameof(System) } } stream
                && ConsoleStreams.Contains(stream.Name);
    }

    // The twin to suggest: with the token when one is in scope, else without one, else one whose token is optional.
    private static IMethodSymbol? Twin(WalkContext ctx, InvocationExpressionSyntax invocation, IMethodSymbol method, bool hasToken)
    {
        var twins = Overloads.Of(method, method.Name + AsyncSuffix)
            .Where(candidate => IsTwin(method, candidate) && ctx.Model.IsAccessible(invocation.SpanStart, candidate) && !IsObsolete(candidate))
            .Where(candidate => IsAvailable(ctx, candidate, TakesToken(method, candidate)))
            .ToList();
        var withToken = twins.Where(candidate => TakesToken(method, candidate)).ToList();
        return (hasToken ? withToken.FirstOrDefault() : null)
            ?? twins.Find(candidate => !TakesToken(method, candidate))
            ?? withToken.Find(candidate => candidate.Parameters[^1].IsOptional);
    }

    private static bool IsTwin(IMethodSymbol method, IMethodSymbol candidate) =>
        candidate.IsStatic == method.IsStatic
        && candidate.TypeParameters.Length == method.TypeParameters.Length
        && (candidate.Parameters.Length == method.Parameters.Length || TakesToken(method, candidate))
        && method.Parameters.Zip(candidate.Parameters).All(pair => Overloads.SameParameter(pair.First, pair.Second))
        && AwaitsTo(candidate.ReturnType, method);

    private static bool TakesToken(IMethodSymbol method, IMethodSymbol candidate) =>
        candidate.Parameters.Length == method.Parameters.Length + 1 && Overloads.IsToken(candidate.Parameters[^1].Type);

    // `Task`/`ValueTask` for a `void` method, `Task<T>`/`ValueTask<T>` with the same displayed `T` otherwise.
    private static bool AwaitsTo(ITypeSymbol returned, IMethodSymbol method) =>
        returned is INamedTypeSymbol named && IsAwaitable(named)
        && (method.ReturnsVoid
            ? named.TypeArguments.Length == 0
            : named.TypeArguments is [var result] && result.ToDisplayString() == method.ReturnType.ToDisplayString());

    private static bool IsObsolete(IMethodSymbol method) =>
        method.GetAttributes().Any(attribute => attribute.AttributeClass is { } kind && Symbols.QualifiedName(kind) == ObsoleteName);

    // Every target has the twin: each entry of `NewerTwins` for it or a method it overrides allows it, and a platform
    // `DisposeAsync` needs .NET Core 3.0 or .NET Standard 2.1.
    private static bool IsAvailable(WalkContext ctx, IMethodSymbol twin, bool withToken)
    {
        for (var current = twin; current is not null; current = current.OverriddenMethod)
        {
            var type = Symbols.QualifiedName(current.ContainingType);
            string[] keys = [type, $"{type}.{current.Name}", withToken ? $"{type}.{current.Name}{TokenSuffix}" : string.Empty];
            if (Array.Exists(keys, key => NewerTwins.TryGetValue(key, out var api) && !TargetFrameworks.Allow(ctx, api)))
            {
                return false;
            }
        }

        return !(twin.Name == DisposeAsyncName && twin.Locations.All(location => location.IsInMetadata) && !TargetFrameworks.Allow(ctx, TargetFrameworks.NetCore30Standard21));
    }

    // The enclosing method is the twin, or overrides or implements a method of the twin's name: its sync fallback would
    // call itself (D9).
    private static bool IsInsideTwin(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol twin)
    {
        if (invocation.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault() is not { } declaration
            || model.GetDeclaredSymbol(declaration) is not IMethodSymbol enclosing)
        {
            return false;
        }

        return SymbolEqualityComparer.Default.Equals(enclosing.OriginalDefinition, twin.OriginalDefinition)
            || (enclosing.Name == twin.Name && enclosing.IsOverride)
            || enclosing.ExplicitInterfaceImplementations.Any(implemented => implemented.Name == twin.Name)
            || enclosing.ContainingType.AllInterfaces.SelectMany(face => face.GetMembers(twin.Name)).Any(member =>
                SymbolEqualityComparer.Default.Equals(enclosing.ContainingType.FindImplementationForInterfaceMember(member), enclosing));
    }

    private static string? Replacement(InvocationExpressionSyntax invocation, IMethodSymbol method, IMethodSymbol twin, IParameterSymbol? token)
    {
        if (Renamed(invocation.Expression, twin.Name) is not { } callee)
        {
            return null;
        }

        var arguments = invocation.ArgumentList.Arguments.Select(argument => argument.ToString()).ToList();
        if (token is not null && TakesToken(method, twin))
        {
            arguments.Add($"{twin.Parameters[^1].Name}: {token.Name}");
        }

        var awaited = $"await {callee}({string.Join(", ", arguments)})";
        return invocation.Parent is EqualsValueClauseSyntax or ArgumentSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or ExpressionStatementSyntax
            ? awaited
            : $"({awaited})";
    }

    // The callee with its name replaced; null for a `?.` call, which `await` cannot keep.
    private static string? Renamed(ExpressionSyntax callee, string name) =>
        callee switch
        {
            MemberAccessExpressionSyntax member => $"{member.Expression}{member.OperatorToken}{Renamed(member.Name, name)}",
            GenericNameSyntax generic => $"{name}{generic.TypeArgumentList}",
            IdentifierNameSyntax => name,
            _ => null,
        };
}
