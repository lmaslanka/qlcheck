# Compilations run the SDK's source generators, never a package's

Extends 0011. A project's build runs source generators, so a `[GeneratedRegex]` partial method or a
`[JsonSerializable]` context has a body only after they run. Without them the compilation has errors
(CS8795), and every row that skips trees with errors is silent there.

qlcheck now runs the generators that ship in the installed SDK's reference packs, beside the
reference assemblies it already uses: `Microsoft.NETCore.App.Ref` for every compilation, and
`Microsoft.AspNetCore.App.Ref` for projects that use ASP.NET Core. The two generators the SDK turns
off by default (the request delegate and configuration binding generators) run only when the csproj
turns them on, by the SDK's own rule. Analyzers and code fixes in those packs are never run.

Generators from a project's NuGet packages (the `analyzers/` folders listed in `project.assets.json`)
are never loaded. They are third-party code chosen by the repository being scanned, and qlcheck must
not run code from the repositories it scans. A project that relies on a package generator keeps
today's errors in the files that use it, and the error-sensitive rows stay silent there.

Generated trees are context trees, like the global usings: calls bind against them, but no Finding is
reported in them and compilation-wide indexes do not read them.

The trade-off is completeness against running code. SDK generators are Microsoft code shipped with
the runtime that already runs qlcheck, and a generator that throws only loses its own output. Rows
now see generated members, which is hard to undo: Findings that depend on them would change again.
