// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// migration-narrow-column (plan 29, D6): an `AlterColumn` call on the builder parameter of an `Up` override, in a class
// whose base list names `Migration`, that narrows the column by its constant named arguments: a smaller `maxLength`
// (or one set over an unbounded `oldType`), `precision` or `scale`; a smaller `(n)` in `type` than in `oldType` (or
// under `(max)`); a narrower integer SQL type; or a narrower integer CLR type than `oldClrType`. A `Sql(...)` call on
// the builder before it in `Up` exempts it; `Down` is not judged. Generated files are skipped. Finding on the call.
internal static partial class MigrationNarrowColumnPattern
{
    private const string MigrationBase = "Migration";

    private const string UpMethod = "Up";

    private const string AlterColumnMethod = "AlterColumn";

    private const string SqlMethod = "Sql";

    private const string MaxSize = "max";

    private const string IntName = "int";

    private const string NameParameter = "name";

    private const string TableParameter = "table";

    private const string MaxLengthParameter = "maxLength";

    private const string OldMaxLengthParameter = "oldMaxLength";

    private const string TypeParameter = "type";

    private const string OldTypeParameter = "oldType";

    private const string OldClrTypeParameter = "oldClrType";

    private const int EightBytes = 8;

    private const int FourBytes = 4;

    private const int TwoBytes = 2;

    private const int OneByte = 1;

    private static readonly Dictionary<string, int> SqlIntegerWidths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bigint"] = EightBytes, ["int8"] = EightBytes, [IntName] = FourBytes, ["integer"] = FourBytes, ["int4"] = FourBytes,
        ["smallint"] = TwoBytes, ["int2"] = TwoBytes, ["tinyint"] = OneByte,
    };

    private static readonly Dictionary<string, int> ClrIntegerWidths = new(StringComparer.Ordinal)
    {
        ["long"] = EightBytes, ["ulong"] = EightBytes, ["Int64"] = EightBytes, ["UInt64"] = EightBytes,
        [IntName] = FourBytes, ["uint"] = FourBytes, ["Int32"] = FourBytes, ["UInt32"] = FourBytes,
        ["short"] = TwoBytes, ["ushort"] = TwoBytes, ["Int16"] = TwoBytes, ["UInt16"] = TwoBytes,
        ["byte"] = OneByte, ["sbyte"] = OneByte, ["Byte"] = OneByte, ["SByte"] = OneByte,
    };

    private static readonly HashSet<string> UnboundedTypes = new(StringComparer.OrdinalIgnoreCase) { "text", "ntext" };

    private static readonly Func<Arguments, string?>[] Rules = [MaxLength, MaxLengthUnderUnbounded, Precision, Scale, TypeLength, SqlInteger, ClrInteger];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var method in ctx.Nodes(SyntaxKind.MethodDeclaration).OfType<MethodDeclarationSyntax>())
        {
            if (IsMigrationUp(method))
            {
                Judge(ctx, id, method);
            }
        }
    }

    private static bool IsMigrationUp(MethodDeclarationSyntax method) =>
        method is { Identifier.ValueText: UpMethod, ParameterList.Parameters.Count: 1, Parent: ClassDeclarationSyntax { BaseList: { } bases } }
        && method.Modifiers.Any(SyntaxKind.OverrideKeyword)
        && bases.Types.Any(type => LastName(type.Type) == MigrationBase);

    private static void Judge(WalkContext ctx, string id, MethodDeclarationSyntax method)
    {
        var builder = method.ParameterList.Parameters[0].Identifier.ValueText;
        foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver, Name: var name } || receiver.Identifier.ValueText != builder)
            {
                continue;
            }

            if (name.Identifier.ValueText == SqlMethod)
            {
                return;
            }

            var arguments = new Arguments(invocation, name);
            if (name.Identifier.ValueText == AlterColumnMethod && Rules.Select(rule => rule(arguments)).FirstOrDefault(change => change is not null) is { } change)
            {
                ctx.Report(id, invocation, $"Column `{arguments.Text(NameParameter)}` of `{arguments.Text(TableParameter)}`: {change}.");
            }
        }
    }

    private static string? MaxLength(Arguments arguments) =>
        arguments.Number(MaxLengthParameter) is { } size && arguments.Number(OldMaxLengthParameter) is { } old && size < old ? $"max length {old} to {size}" : null;

    private static string? MaxLengthUnderUnbounded(Arguments arguments) =>
        arguments.Number(MaxLengthParameter) is { } size && arguments.Number(OldMaxLengthParameter) is null && arguments.Text(OldTypeParameter) is { } oldType && IsUnbounded(oldType)
            ? $"{oldType} to max length {size}"
            : null;

    private static string? Precision(Arguments arguments) =>
        arguments.Number("precision") is { } size && arguments.Number("oldPrecision") is { } old && size < old ? $"precision {old} to {size}" : null;

    private static string? Scale(Arguments arguments) =>
        arguments.Number("scale") is { } size && arguments.Number("oldScale") is { } old && size < old ? $"scale {old} to {size}" : null;

    // `nvarchar(10)` under `nvarchar(50)` or `nvarchar(max)`.
    private static string? TypeLength(Arguments arguments)
    {
        if (arguments.Text(TypeParameter) is not { } type || arguments.Text(OldTypeParameter) is not { } oldType || Size(type) is not { } size)
        {
            return null;
        }

        return IsUnbounded(oldType) || Size(oldType) is { } old && size < old ? $"{oldType} to {type}" : null;
    }

    private static string? SqlInteger(Arguments arguments) =>
        arguments.Text(TypeParameter) is { } type && arguments.Text(OldTypeParameter) is { } oldType
        && SqlIntegerWidths.TryGetValue(type, out var width) && SqlIntegerWidths.TryGetValue(oldType, out var oldWidth) && width < oldWidth
            ? $"{oldType} to {type}"
            : null;

    private static string? ClrInteger(Arguments arguments) =>
        arguments.ClrType is { } clrType && arguments.OldClrType is { } oldClrType
        && ClrIntegerWidths.TryGetValue(clrType, out var width) && ClrIntegerWidths.TryGetValue(oldClrType, out var oldWidth) && width < oldWidth
            ? $"{oldClrType} to {clrType}"
            : null;

    private static bool IsUnbounded(string type) => UnboundedTypes.Contains(type) || SizeText(type) is { } size && size.Equals(MaxSize, StringComparison.OrdinalIgnoreCase);

    private static int? Size(string type) => int.TryParse(SizeText(type), NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) ? size : null;

    private static string? SizeText(string type) => SizePattern().Match(type) is { Success: true } match ? match.Groups[1].Value.Trim() : null;

    private static string LastName(TypeSyntax type) =>
        type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };

    [GeneratedRegex(@"\(\s*([^,)]+)")]
    private static partial Regex SizePattern();

    // The named arguments of one `AlterColumn` call, read as constants.
    private sealed class Arguments(InvocationExpressionSyntax invocation, SimpleNameSyntax name)
    {
        private readonly Dictionary<string, ExpressionSyntax> _named = invocation.ArgumentList.Arguments
            .Where(argument => argument.NameColon is not null)
            .GroupBy(argument => argument.NameColon!.Name.Identifier.ValueText)
            .ToDictionary(group => group.Key, group => group.First().Expression, StringComparer.Ordinal);

        public string? ClrType => name is GenericNameSyntax { TypeArgumentList.Arguments: [var type] } ? LastTypeName(type) : null;

        public string? OldClrType => _named.GetValueOrDefault(OldClrTypeParameter) is TypeOfExpressionSyntax typeOf ? LastTypeName(typeOf.Type) : null;

        public int? Number(string parameter) =>
            _named.GetValueOrDefault(parameter) is LiteralExpressionSyntax { Token.Value: int value } ? value : null;

        public string? Text(string parameter) =>
            _named.GetValueOrDefault(parameter) is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) ? literal.Token.ValueText : null;

        private static string? LastTypeName(TypeSyntax type) => type is PredefinedTypeSyntax predefined ? predefined.Keyword.ValueText : LastName(type);
    }
}
