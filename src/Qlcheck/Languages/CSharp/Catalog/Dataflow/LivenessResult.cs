// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Dataflow;

// What `Liveness.Analyze` found: the simple stores no path reads, and the locals and parameters live on entry to each
// block, indexed by block ordinal (block 0 is the entry block).
internal sealed record LivenessResult(IReadOnlyList<ISimpleAssignmentOperation> DeadStores, IReadOnlyList<IReadOnlySet<ISymbol>> LiveIn);
