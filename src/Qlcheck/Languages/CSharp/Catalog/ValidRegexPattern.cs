// Copyright (c) qlcheck contributors.
using System.Text.RegularExpressions;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// valid-regex (plan 24a): a constant pattern passed where a regular expression is expected (`RegexCalls`, D16) that
// `Regex` rejects with the call's options (`Compiled` dropped): the parser's text is the detail. `[GeneratedRegex]`
// is skipped, since its generator already fails the build (SYSLIB1042). Generated files are skipped. Finding on the
// pattern argument.
internal static class ValidRegexPattern
{
    private const string GeneratedRegexType = "System.Text.RegularExpressions.GeneratedRegexAttribute";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var (target, arguments) in RegexCalls.Calls(ctx))
        {
            if (Symbols.QualifiedName(target.ContainingType) == GeneratedRegexType)
            {
                continue;
            }

            foreach (var pattern in RegexCalls.Constants(arguments))
            {
                if (ParseError(pattern) is { } error)
                {
                    ctx.Report(id, pattern.Argument.Value.Syntax, error);
                }
            }
        }
    }

    // The parser's message, or null for a valid pattern.
    private static string? ParseError(RegexPattern pattern)
    {
        try
        {
            _ = new Regex(pattern.Pattern, pattern.Options & ~RegexOptions.Compiled);
            return null;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return exception.Message;
        }
    }
}
