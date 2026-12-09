// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog;

internal static class Thresholds
{
    internal const int MethodComplexity = 10;

    internal const int CognitiveMethod = 15;

    internal const int CognitiveProperty = 3;

    internal const int NestingDepth = 3;

    internal const int TooManyParameters = 7;

    internal const int FileLength = 1000;

    internal const int FunctionLength = 80;

    internal const int InheritanceDepth = 5;

    internal const int ClassCoupling = 30;

    internal const int TypeArity = 2;

    internal const int MethodArity = 3;

    internal const int CaseLength = 8;

    internal const int MagicLiteralRepeats = 2;

    internal const int MagicStringLength = 40;

    internal const int SharedLiteralFiles = 2;

    // A target fed more distinct literals than this is a generic sink (Assert.Equal's `expected`), not one concept.
    internal const int SharedLiteralSinkValues = 5;

    internal const int ExpressionComplexity = 3;

    internal const int SwitchCases = 30;

    internal const int TooManyLogs = 5;

    internal const int RequestMegabytes = 8;

    internal const int DuplicateTokens = 50;

    internal const int DuplicateStatements = 4;

    internal const int DuplicateOthersNamed = 3;

    // strong-crypto-key (plan 32): the smallest acceptable key, in bits.
    internal const int RsaMinKeyBits = 2048;

    internal const int DsaMinKeyBits = 2048;

    internal const int EcMinKeyBits = 224;
}
