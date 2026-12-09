// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Dataflow;

// What `Liveness.Analyze` found: the simple stores no path reads, the tracked symbols live on entry to each block,
// indexed by block ordinal (block 0 is the entry block), and those live right after a barrier operation (empty without
// a barrier predicate).
internal sealed record LivenessResult(IReadOnlyList<ISimpleAssignmentOperation> DeadStores, IReadOnlyList<IReadOnlySet<ISymbol>> LiveIn, IReadOnlySet<ISymbol> CrossBarrier);
