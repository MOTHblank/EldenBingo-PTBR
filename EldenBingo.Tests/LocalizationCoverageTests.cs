using System.Text;
using System.Text.RegularExpressions;
using EldenBingoCommon;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace EldenBingo.Tests;

public class LocalizationCoverageTests
{
    private static readonly string Root = FindRepositoryRoot();

    private static readonly Dictionary<string, string> Translations = ReadTranslations();

    // Existing designer-only captions, including known untranslated captions.
    // Do not add entries for new UI text without an explicit localization decision.
    private static readonly HashSet<string> ExistingDesignerExceptions = new(StringComparer.Ordinal)
    {
        "MainForm.Designer.cs|toolStrip1",
        "MainForm.Designer.cs|Elden Bingo",
        "UI/CreateLobbyForm.Designer.cs|(optional)",
        "UI/CreateLobbyForm.Designer.cs|Admin Password:",
        "UI/CreateLobbyForm.Designer.cs|User Info",
        "UI/CreateLobbyForm.Designer.cs|Room Info",
        "UI/CreateLobbyForm.Designer.cs|Seed: 0",
        "UI/ClientListControl.Designer.cs|Ban user from lobby",
        "UI/ClientListControl.Designer.cs|Promote to admin",
        "UI/KeywordColorsEditorForm.Designer.cs|toolStrip1",
        "UI/SettingsDialog.Designer.cs|X:",
        "UI/SettingsDialog.Designer.cs|Y:",
        "UI/SettingsDialog.Designer.cs|FontName",
        "UI/SettingsDialog.Designer.cs|(%x% active rules)",
        "UI/SetTeamNameDialog.Designer.cs|Team name (leave blank to reset):",
        "UI/KeybindingControl.Designer.cs|ButtonName",
        "UI/KeybindingControl.Designer.cs|X"
    };

    [Fact]
    public void LiteralAndConstantLocalizationCallsHaveTranslations()
    {
        var missing = new List<string>();
        foreach (var project in new[] { "EldenBingo", "EldenBingoCommon" })
        {
            foreach (var file in SourceFiles(project))
            {
                var tree = Parse(file);
                var syntax = tree.GetRoot();
                foreach (var call in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (call.Expression is not MemberAccessExpressionSyntax member ||
                        member.Name.Identifier.ValueText != "GetString" ||
                        member.Expression.ToString() != "LocalizationManager" ||
                        call.ArgumentList.Arguments.Count != 1)
                        continue;

                    var keys = ResolveKeys(call.ArgumentList.Arguments[0].Expression, syntax).ToArray();
                    var location = $"{Path.GetRelativePath(Root, file)}:{tree.GetLineSpan(call.Span).StartLinePosition.Line + 1}";
                    if (keys.Length == 0)
                        missing.Add($"{location}: cannot resolve translation key; add explicit coverage for dynamic keys");
                    foreach (var key in keys)
                        if (!Translations.ContainsKey(key))
                            missing.Add($"{location}: {key}");
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void NewDesignerCaptionsHaveTranslationKeys()
    {
        var missing = new List<string>();
        foreach (var file in SourceFiles("EldenBingo").Where(f => f.EndsWith(".Designer.cs", StringComparison.Ordinal)))
        {
            var relative = Path.GetRelativePath(Path.Combine(Root, "EldenBingo"), file).Replace('\\', '/');
            foreach (var assignment in Parse(file).GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                var name = assignment.Left switch
                {
                    MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                    _ => ""
                };
                if (name is not ("Text" or "ToolTipText" or "PlaceholderText") ||
                    assignment.Right is not LiteralExpressionSyntax literal ||
                    !literal.IsKind(SyntaxKind.StringLiteralExpression))
                    continue;

                string key = literal.Token.ValueText;
                if (!key.Any(char.IsLetter) || Translations.ContainsKey(key) ||
                    ExistingDesignerExceptions.Contains($"{relative}|{key}"))
                    continue;

                missing.Add($"{relative}: {key}");
            }
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void GeneratedClassAndTeamKeysHaveTranslations()
    {
        var keys = Enum.GetNames<EldenRingClasses>()
            .Concat(BingoConstants.TeamColors.Select(color => $"{color.Name} Team"))
            .Append("Spectator");
        foreach (var key in keys)
            Assert.True(Translations.ContainsKey(key), $"Missing generated key: {key}");
    }

    [Fact]
    public void TranslationsPreserveFormattingPlaceholders()
    {
        foreach (var (english, portuguese) in Translations)
        {
            Assert.False(string.IsNullOrWhiteSpace(portuguese), $"Empty translation: {english}");
            Assert.Equal(Placeholders(english), Placeholders(portuguese));
        }
    }

    [Theory]
    [InlineData("{0} / {1:N2}", "{1:N2} / {0}", true)]
    [InlineData("{0} / {1}", "{0}", false)]
    [InlineData("{0:N2}", "{0:N0}", false)]
    [InlineData("%x% %x%", "%x%", false)]
    [InlineData("{{0}} %x%", "%x% {{0}}", true)]
    public void PlaceholderComparisonHandlesOrderingAndEscapes(string english, string portuguese, bool equal)
    {
        Assert.Equal(equal, Placeholders(english).SequenceEqual(Placeholders(portuguese)));
    }

    private static string[] Placeholders(string value)
    {
        // Parse first to reject malformed composite format strings, then compare
        // the indexed placeholders and format specifiers (alignment may vary).
        if (value.Contains('{') || value.Contains('}'))
            CompositeFormat.Parse(value);

        return Regex.Matches(value, @"\{\{|\}\}|\{(\d+)(?:\s*,\s*[+-]?\d+)?\s*(?::([^}]*))?\}|%(\w+)%")
            .Cast<System.Text.RegularExpressions.Match>()
            .Where(match => match.Groups[1].Success || match.Groups[3].Success)
            .Select(match => match.Groups[1].Success
                ? $"index:{int.Parse(match.Groups[1].Value)}:{match.Groups[2].Value}"
                : $"token:{match.Groups[3].Value}")
            .OrderBy(token => token, StringComparer.Ordinal)
            .ToArray();
    }

    private static IEnumerable<string> ResolveKeys(ExpressionSyntax expression, SyntaxNode syntax)
    {
        if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            return new[] { literal.Token.ValueText };

        if (expression is ParenthesizedExpressionSyntax parenthesized)
            return ResolveKeys(parenthesized.Expression, syntax);

        if (expression is ConditionalExpressionSyntax conditional)
        {
            var yes = ResolveKeys(conditional.WhenTrue, syntax).ToArray();
            var no = ResolveKeys(conditional.WhenFalse, syntax).ToArray();
            return yes.Length > 0 && no.Length > 0 ? yes.Concat(no) : Array.Empty<string>();
        }

        if (expression is IdentifierNameSyntax identifier)
        {
            var constants = syntax.DescendantNodes().OfType<FieldDeclarationSyntax>()
                .Where(field => field.Modifiers.Any(SyntaxKind.ConstKeyword))
                .SelectMany(field => field.Declaration.Variables)
                .Where(variable => variable.Identifier.ValueText == identifier.Identifier.ValueText)
                .Select(variable => variable.Initializer?.Value)
                .OfType<LiteralExpressionSyntax>()
                .Where(value => value.IsKind(SyntaxKind.StringLiteralExpression))
                .ToArray();

            if (constants.Length == 1)
                return new[] { constants[0].Token.ValueText };
        }

        return Array.Empty<string>();
    }

    private static Dictionary<string, string> ReadTranslations()
    {
        var source = Parse(Path.Combine(Root, "EldenBingoCommon", "LocalizationManager.cs")).GetRoot();
        var dictionary = source.DescendantNodes().OfType<VariableDeclaratorSyntax>()
            .Single(variable => variable.Identifier.ValueText == "PtBrStrings");
        return dictionary.DescendantNodes().OfType<InitializerExpressionSyntax>()
            .Where(entry => entry.IsKind(SyntaxKind.ComplexElementInitializerExpression))
            .ToDictionary(entry => ((LiteralExpressionSyntax)entry.Expressions[0]).Token.ValueText,
                entry => ((LiteralExpressionSyntax)entry.Expressions[1]).Token.ValueText,
                StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> SourceFiles(string project) =>
        Directory.EnumerateFiles(Path.Combine(Root, project), "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Path.Combine(Root, project), path)
                .Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static SyntaxTree Parse(string path) => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path);

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "EldenBingo.sln")))
                return dir.FullName;

        throw new DirectoryNotFoundException("Could not locate EldenBingo.sln above the test output directory.");
    }
}
