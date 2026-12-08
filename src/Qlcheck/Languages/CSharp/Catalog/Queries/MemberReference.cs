// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// One reference to a field or property: the name, the model of its tree, and how it is used.
internal sealed record MemberReference(IdentifierNameSyntax Name, SemanticModel Model, MemberReferenceKind Kind);
