// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;
using Qlcheck.Scan;

namespace Qlcheck.Languages.CSharp.Catalog;

internal sealed class WalkContext
{
    private readonly IReadOnlyDictionary<string, string> _messages;

    private readonly ILookup<SyntaxKind, SyntaxNode> _byKind;

    private readonly IReadOnlySet<string> _selected;

    private readonly Lazy<DataflowCache> _dataflow;

    internal WalkContext(
        string path,
        string text,
        SyntaxTree tree,
        SemanticModel model,
        IReadOnlyDictionary<string, string> messages,
        ILookup<SyntaxKind, SyntaxNode> byKind,
        ProjectFacts project,
        IReadOnlySet<string> selected)
    {
        Path = path;
        Text = text;
        Tree = tree;
        Model = model;
        _messages = messages;
        _byKind = byKind;
        IsTestFile = TestPaths.IsTest(path);
        Project = project;
        _selected = selected;
        _dataflow = new Lazy<DataflowCache>(() => new DataflowCache(tree, model));
    }

    public string Path { get; }

    public string Text { get; }

    public SyntaxTree Tree { get; }

    public SemanticModel Model { get; }

    public bool IsTestFile { get; }

    // The file's project: target frameworks and build properties; empty for a loose file (plan 24a).
    public ProjectFacts Project { get; }

    public IReadOnlyList<string> TargetFrameworks => Project.TargetFrameworks;

    public List<Finding> Findings { get; } = [];

    // Control-flow graphs and taint hits of this file, built on first use and shared by rows.
    public DataflowCache Dataflow => _dataflow.Value;

    public static WalkContext Create(
        SourceFile file,
        SyntaxTree tree,
        SemanticModel model,
        IReadOnlyDictionary<string, string> messages,
        ProjectFacts? project = null,
        IReadOnlySet<string>? selected = null)
    {
        var byKind = tree.GetRoot().DescendantNodes().ToLookup(node => node.Kind());
        return new WalkContext(
            file.Path,
            file.Text,
            tree,
            model,
            messages,
            byKind,
            project ?? ProjectFacts.None,
            selected ?? messages.Keys.ToHashSet(StringComparer.Ordinal));
    }

    // Whether a Check runs on this file: selected for the run and not disabled here (plan 24a, D3).
    public bool IsSelected(string id) => _selected.Contains(id);

    public IEnumerable<SyntaxNode> Nodes(SyntaxKind kind) => _byKind[kind];

    public string Message(string id) => _messages[id];

    public void Report(string id, SyntaxNode node) =>
        Findings.Add(Finding.At(id, Path, node, _messages[id]));

    public void Report(string id, SyntaxToken token) =>
        Findings.Add(Finding.At(id, Path, token, _messages[id]));

    public void Report(string id, Location location) =>
        Findings.Add(Finding.At(id, Path, location, _messages[id]));

    public void Report(string id, SyntaxNode node, string detail)
    {
        var message = $"{_messages[id]} {detail}";
        Findings.Add(Finding.At(id, Path, node, message));
    }

    public void Report(string id, SyntaxToken token, string detail)
    {
        var message = $"{_messages[id]} {detail}";
        Findings.Add(Finding.At(id, Path, token, message));
    }

    public void ReportWith(string id, SyntaxNode node, string? replacement) =>
        Findings.Add(Finding.At(id, Path, node, _messages[id], replacement));

    public void ReportCustom(string id, SyntaxNode node, string message, string? replacement = null) =>
        Findings.Add(Finding.At(id, Path, node, message, replacement));

    public void ReportCustom(string id, SyntaxToken token, string message, string? replacement = null) =>
        Findings.Add(Finding.At(id, Path, token, message, replacement));
}
