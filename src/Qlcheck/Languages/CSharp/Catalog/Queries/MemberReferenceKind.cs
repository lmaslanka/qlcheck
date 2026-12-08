// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// How a reference to a field or property uses it (`MemberReferences`).
internal enum MemberReferenceKind
{
    // Its value is used.
    Read,

    // The target of `=`, an object-initializer entry included.
    Write,

    // An `out` argument.
    Out,

    // A `ref` argument.
    Ref,

    // `++`, `--` or a compound assignment used as a statement: written, its result unused.
    StatementUpdate,

    // `++`, `--` or a compound assignment whose result is used.
    ExpressionUpdate,

    // An element of a tuple on the left of `=`.
    Deconstruction,

    // The argument of `nameof`.
    NameOf,
}
