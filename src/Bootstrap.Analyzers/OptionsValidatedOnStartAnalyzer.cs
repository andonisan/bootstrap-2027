using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

/// <summary>
/// OPT001. A call to <c>AddOptions&lt;T&gt;()</c> on an IServiceCollection starts a chain of OptionsBuilder calls; one of
/// them has to be <c>ValidateOnStart</c>. A builder kept in a variable is reported too: the chain is the only form the
/// rule reads.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptionsValidatedOnStartAnalyzer : DiagnosticAnalyzer
{
    private const string Extensions = "Microsoft.Extensions.DependencyInjection.OptionsServiceCollectionExtensions";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.OptionsValidatedOnStart];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Invocation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name != "AddOptions" || !method.IsGenericMethod || method.ContainingType?.ToDisplayString() != Extensions)
            return;

        if (Chain(invocation).Any(call => call.TargetMethod.Name == "ValidateOnStart"))
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.OptionsValidatedOnStart, invocation.Syntax.GetLocation(), method.TypeArguments[0].Name));
    }

    /// <summary>The calls made on the result of <paramref name="start"/>, one after the other: <c>.BindConfiguration(...).ValidateOnStart()</c>.</summary>
    private static IEnumerable<IInvocationOperation> Chain(IInvocationOperation start)
    {
        IOperation current = start;
        while (true)
        {
            var parent = current.Parent;
            if (parent is IConversionOperation)
            {
                current = parent;
                continue;
            }
            if (parent is IArgumentOperation { Parent: IInvocationOperation extension } argument
                && extension.TargetMethod.IsExtensionMethod && extension.Arguments.Length > 0 && extension.Arguments[0] == argument)
            {
                current = extension;
                yield return extension;
                continue;
            }
            if (parent is IInvocationOperation call && call.Instance == current)
            {
                current = call;
                yield return call;
                continue;
            }
            yield break;
        }
    }
}
