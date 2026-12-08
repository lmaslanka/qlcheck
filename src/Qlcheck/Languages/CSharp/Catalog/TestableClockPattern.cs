// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// testable-clock (plan 24a, opt-in): every system clock read (`Clock.Read`) in non-test code, except (D7) the
// composition root (top-level statements, a static `Main`, a type named `Program` or `Startup`) and clock
// implementations (a type deriving from `System.TimeProvider`, or a member whose whole body is the read). The detail
// names the fix that fits: `GetUtcNow()` where datetime-utc would report, `GetTimestamp()` where
// no-datetime-now-timing would (D3). Generated files are skipped. Finding on the read.
internal static class TestableClockPattern
{
    internal const string Id = "testable-clock";

    private const string Recorded = "This one records local time as an instant: use `GetUtcNow()`.";

    private const string Timing = "This one measures elapsed time: use `GetTimestamp()` and `GetElapsedTime(start)`.";

    private const string MainMethod = "Main";

    private const string TimeProviderType = "System.TimeProvider";

    private static readonly HashSet<string> RootTypes = new(StringComparer.Ordinal) { "Program", "Startup" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile || GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var timed = NowTimingPattern.Timings(ctx).SelectMany(timing => new[] { timing.Now, timing.Start }).ToHashSet();
        foreach (var node in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression))
        {
            var access = (ExpressionSyntax)node;
            if (Clock.Read(ctx.Model, access) is null || IsExempt(ctx.Model, access))
            {
                continue;
            }

            Report(ctx, id, access, timed.Contains(access));
        }
    }

    private static void Report(WalkContext ctx, string id, ExpressionSyntax access, bool timed)
    {
        if (timed)
        {
            ctx.Report(id, access, Timing);
            return;
        }

        if (DateTimeUtcPattern.IsRecorded(ctx, access))
        {
            ctx.Report(id, access, Recorded);
            return;
        }

        ctx.Report(id, access);
    }

    private static bool IsExempt(SemanticModel model, ExpressionSyntax access) =>
        access.Ancestors().Any(ancestor => ancestor is GlobalStatementSyntax)
        || IsWholeBody(access)
        || IsInMain(model, access)
        || IsRootOrClockType(model, access);

    // `=> DateTime.Now` or `{ return DateTime.Now; }` as the body of a member (not a lambda).
    private static bool IsWholeBody(ExpressionSyntax access)
    {
        var value = Shapes.Outermost(access);
        return value.Parent switch
        {
            ArrowExpressionClauseSyntax => true,
            ReturnStatementSyntax { Parent: BlockSyntax { Statements.Count: 1, Parent: BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax } } => true,
            _ => false,
        };
    }

    private static bool IsInMain(SemanticModel model, ExpressionSyntax access) =>
        access.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } declaration
        && model.GetDeclaredSymbol(declaration) is { Name: MainMethod, IsStatic: true };

    private static bool IsRootOrClockType(SemanticModel model, ExpressionSyntax access)
    {
        var type = access.FirstAncestorOrSelf<BaseTypeDeclarationSyntax>() is { } declaration ? model.GetDeclaredSymbol(declaration) : null;
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (RootTypes.Contains(current.Name) || Symbols.Is(current, TimeProviderType))
            {
                return true;
            }
        }

        return false;
    }
}
