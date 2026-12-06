using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentsExpireAnalyzer : DiagnosticAnalyzer
{
    private static readonly Regex Expiry = new(@"^until (\d{4}-\d{2}-\d{2}): \S", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex Opening = new(@"^\s*(///?|/\*\*?)\s?", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.CommentsExpire, Rules.NoPragmaWarningDisable];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Analyze);
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var today = TodayOf(context.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
        foreach (var trivia in context.Tree.GetRoot(context.CancellationToken).DescendantTrivia(descendIntoTrivia: true))
        {
            if (IsComment(trivia))
            {
                var problem = ProblemOf(trivia.ToFullString(), today);
                if (problem is not null)
                    context.ReportDiagnostic(Diagnostic.Create(Rules.CommentsExpire, trivia.GetLocation(), problem));
            }
            else if (trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax pragma && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.NoPragmaWarningDisable, pragma.GetLocation()));
            }
        }
    }

    private static bool IsComment(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
        || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
        || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
        || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);

    private static DateTime? TodayOf(AnalyzerConfigOptions options) =>
        options.TryGetValue(Rules.TodayOption, out var value) && ParseDay(value) is { } day ? day : null;

    private static DateTime? ParseDay(string text) =>
        DateTime.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static string? ProblemOf(string comment, DateTime? today)
    {
        var match = Expiry.Match(Opening.Replace(comment, string.Empty, 1));
        if (!match.Success)
            return "This comment has no expiry; say it with a name or a test, move its why to a decision or a practice sheet, or start it with 'until YYYY-MM-DD: reason' if it is temporary";
        if (ParseDay(match.Groups[1].Value) is not { } day)
            return $"'{match.Groups[1].Value}' is not a day; write it as YYYY-MM-DD";
        if (today is not { } now)
            return null;
        var days = (day - now).Days;
        if (days < 0)
            return $"This comment expired on {match.Groups[1].Value}; remove it and what it was waiting for";
        if (days > Rules.CommentDaysAhead)
            return $"This comment expires on {match.Groups[1].Value}, {days.ToString(CultureInfo.InvariantCulture)} days after {now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}; a temporary comment lasts at most {Rules.CommentDaysAhead.ToString(CultureInfo.InvariantCulture)} days";
        return null;
    }
}
