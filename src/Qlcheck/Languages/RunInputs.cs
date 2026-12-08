using Qlcheck.Scan;

namespace Qlcheck.Languages;

// Repository-level inputs a Language needs beyond the files and Checks: the declared architecture, and the
// `.qlcheck_disable` files, so a row can ask whether another Check runs on its file (plan 24a, D3). A record, so the
// next repository file does not change ILanguage again.
internal sealed record RunInputs(ArchitectureFiles Architecture, DisableFiles? Disabled = null)
{
    public static RunInputs None { get; } = new(ArchitectureFiles.None);
}
