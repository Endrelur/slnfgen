using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Holds one parsed source file of a layer, so that rules can look at what the code says rather than at what the compiler
/// emitted, and can name the line of a finding.
/// </summary>
/// <param name="RelativePath">The path of the file, relative to the source folder of the layer.</param>
/// <param name="Tree">The parsed syntax tree of the file.</param>
internal sealed record SourceFile(string RelativePath, SyntaxTree Tree)
{
    /// <summary>
    /// Gets the syntax root of the file.
    /// </summary>
    public CompilationUnitSyntax Root => Tree.GetCompilationUnitRoot();

    /// <summary>
    /// Parses one file of a layer. The path is kept relative, so a finding names the file the way the repository does.
    /// </summary>
    /// <param name="layer">The layer that owns the file.</param>
    /// <param name="relativePath">The path of the file, relative to the source folder of the layer.</param>
    /// <returns>The parsed file.</returns>
    public static SourceFile Read(LayerInfo layer, string relativePath)
    {
        string fullPath = Path.Combine(layer.SourceDirectory, relativePath);
        string text = File.ReadAllText(fullPath);
        return new SourceFile(relativePath, CSharpSyntaxTree.ParseText(text, path: fullPath));
    }

    /// <summary>
    /// Describes a syntax node as a file, a line and a text, so that a failing rule names the place to fix.
    /// </summary>
    /// <param name="node">The node to describe.</param>
    /// <param name="description">What the node is.</param>
    /// <returns>The location and the description.</returns>
    public string Describe(SyntaxNode node, string description)
    {
        int line = Tree.GetLineSpan(node.Span).StartLinePosition.Line + 1;
        return $"{RelativePath}:{line} {description}";
    }
}
