// Copyright (c) qlcheck contributors.
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Qlcheck.Languages.CSharp;

// The source generators shipped in the installed SDK's reference packs (ADR 0015): the NETCore pack's
// for every compilation, the ASP.NET Core pack's for projects that use it. Generators from a
// project's packages are never loaded, and the packs' analyzers and code fixes are never run.
internal static class SdkGenerators
{
    private const string TrueValue = "true";

    private const string DllPattern = "*.dll";

    private const string PublishTrimmed = "PublishTrimmed";

    private const string PublishAot = "PublishAot";

    private static readonly string[] GeneratorDir = ["analyzers", "dotnet", "cs"];

    // Generators the SDK removes unless their property turns them on (`OffByDefaultAnalyzer` in
    // Microsoft.NET.Sdk.FrameworkReferenceResolution.targets), by assembly name.
    private static readonly Dictionary<string, string> OptIn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.AspNetCore.Http.RequestDelegateGenerator"] = "EnableRequestDelegateGenerator",
        ["Microsoft.Extensions.Configuration.Binder.SourceGeneration"] = "EnableConfigurationBindingGenerator",
    };

    private static readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<ISourceGenerator>>> Packs = new(StringComparer.Ordinal);

    // Null settings are a loose file outside any project: the NETCore generators only.
    public static IReadOnlyList<ISourceGenerator> For(ProjectSettings? settings)
    {
        var generators = InPack(SharedFrameworks.RefPack(SharedFrameworks.NetCoreApp));
        if (settings is null || !SharedFrameworks.UsesAspNetCore(settings))
        {
            return generators;
        }

        var aspNetCore = InPack(SharedFrameworks.RefPack(SharedFrameworks.AspNetCoreApp));
        return generators.Concat(aspNetCore.Where(generator => IsOn(generator, settings))).ToList();
    }

    // Loaded once per pack folder per process, like the reference assemblies.
    public static IReadOnlyList<ISourceGenerator> InPack(string? pack)
    {
        if (pack is null)
        {
            return [];
        }

        var dir = Path.Combine([pack, .. GeneratorDir]);
        return Packs.GetOrAdd(dir, key => new Lazy<IReadOnlyList<ISourceGenerator>>(() => Load(key))).Value;
    }

    private static IReadOnlyList<ISourceGenerator> Load(string dir)
    {
        if (!Directory.Exists(dir))
        {
            return [];
        }

        var loader = new PackLoader();
        var paths = Directory.GetFiles(dir, DllPattern).Order(StringComparer.Ordinal).ToList();
        paths.ForEach(loader.AddDependencyLocation);
        return paths
            .SelectMany(path => new AnalyzerFileReference(path, loader).GetGenerators(LanguageNames.CSharp))
            .ToList();
    }

    // An opt-in generator runs when its property is true, or, with the property unset, when the
    // project publishes trimmed or AOT.
    private static bool IsOn(ISourceGenerator generator, ProjectSettings settings)
    {
        var name = generator.GetGeneratorType().Assembly.GetName().Name ?? string.Empty;
        if (!OptIn.TryGetValue(name, out var property))
        {
            return true;
        }

        if (settings.Properties.TryGetValue(property, out var value) && value.Length > 0)
        {
            return IsTrue(value);
        }

        return IsTrue(settings.Properties.GetValueOrDefault(PublishTrimmed)) || IsTrue(settings.Properties.GetValueOrDefault(PublishAot));
    }

    private static bool IsTrue(string? value) => string.Equals(value, TrueValue, StringComparison.OrdinalIgnoreCase);

    // One load context per pack folder, so a generator's shared dependencies (such as
    // Microsoft.Interop.SourceGeneration) load from beside it. Everything else, Roslyn included,
    // resolves from qlcheck's own context, which the generators must share.
    private sealed class PackLoader() : AssemblyLoadContext(name: null), IAnalyzerAssemblyLoader
    {
        private readonly ConcurrentDictionary<string, string> _dependencies = new(StringComparer.OrdinalIgnoreCase);

        public void AddDependencyLocation(string fullPath) =>
            _dependencies.TryAdd(Path.GetFileNameWithoutExtension(fullPath), fullPath);

        public Assembly LoadFromPath(string fullPath) => LoadFromAssemblyPath(fullPath);

        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is { } name && _dependencies.TryGetValue(name, out var path) ? LoadFromAssemblyPath(path) : null;
    }
}
