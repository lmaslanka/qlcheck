// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The caller-information attributes, by `System.Runtime.CompilerServices` symbol (plan 22): caller-info-last and
// no-explicit-caller-info.
internal static class CallerInfo
{
    internal const string MemberName = "System.Runtime.CompilerServices.CallerMemberNameAttribute";

    internal const string FilePath = "System.Runtime.CompilerServices.CallerFilePathAttribute";

    internal const string LineNumber = "System.Runtime.CompilerServices.CallerLineNumberAttribute";

    internal const string ArgumentExpression = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";

    private static readonly string[] All = [MemberName, FilePath, LineNumber, ArgumentExpression];

    // The qualified name of the parameter's caller-info attribute, or null when it has none.
    public static string? Of(IParameterSymbol parameter) =>
        parameter.GetAttributes()
            .Select(attribute => attribute.AttributeClass is { } type ? Symbols.QualifiedName(type) : null)
            .FirstOrDefault(name => name is not null && Array.IndexOf(All, name) >= 0);

    public static bool Has(IParameterSymbol parameter) => Of(parameter) is not null;
}
