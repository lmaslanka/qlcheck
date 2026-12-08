// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-explicit-caller-info (plan 22): an argument written for a `[CallerMemberName]`, `[CallerFilePath]` or
// `[CallerLineNumber]` parameter, which the compiler would fill in (`[CallerArgumentExpression]` is left out, D4).
// Skipped: forwarding a parameter of the enclosing function with the same caller-info attribute, `nameof(...)` passed
// to `[CallerMemberName]`, test files (D5) and generated files (D15). Finding on the argument.
internal static class ExplicitCallerInfoPattern
{
    private static readonly string[] Judged = [CallerInfo.MemberName, CallerInfo.FilePath, CallerInfo.LineNumber];

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile || GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.Argument))
        {
            if (ctx.Model.GetOperation(node) is IArgumentOperation { ArgumentKind: ArgumentKind.Explicit, Parameter: { } parameter } argument
                && CallerInfo.Of(parameter) is { } kind
                && Array.IndexOf(Judged, kind) >= 0
                && !Exempt(kind, Unwrapped(argument.Value)))
            {
                ctx.Report(id, node);
            }
        }
    }

    private static bool Exempt(string kind, IOperation value) =>
        value switch
        {
            IParameterReferenceOperation reference => CallerInfo.Of(reference.Parameter) == kind,
            INameOfOperation => kind == CallerInfo.MemberName,
            _ => false,
        };

    private static IOperation Unwrapped(IOperation value) =>
        value is IConversionOperation { IsImplicit: true } conversion ? Unwrapped(conversion.Operand) : value;
}
