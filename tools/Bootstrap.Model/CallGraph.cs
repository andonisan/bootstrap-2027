using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>A side effect found in a method body: a mail sent or a table written, and where.</summary>
internal sealed record Sink(string Kind, string Target, Location At);

/// <summary>What one method body does: the methods it calls (lambdas inside it included), the types it creates, its side effects.</summary>
internal sealed class MethodFacts
{
    public HashSet<IMethodSymbol> Calls { get; } = new(SymbolEqualityComparer.Default);

    /// <summary>The types it creates with <c>new</c>, each with its first creation.</summary>
    public Dictionary<INamedTypeSymbol, Location> Creates { get; } = new(SymbolEqualityComparer.Default);

    public List<Sink> Sinks { get; } = [];
}

/// <summary>
/// The calls between the methods of the loaded projects. A call through an interface declared in the solution reaches
/// every implementation of it in the solution, so a handler's <c>IMailSender.SendAsync</c> reaches the SMTP client.
/// </summary>
internal sealed class CallGraph
{
    private readonly Dictionary<IMethodSymbol, MethodFacts> _facts = new(SymbolEqualityComparer.Default);
    private readonly List<INamedTypeSymbol> _types = [];
    private readonly Tables _tables;

    private CallGraph(Tables tables) => _tables = tables;

    public IReadOnlyList<INamedTypeSymbol> Types => _types;

    public static CallGraph Build(IReadOnlyList<Compilation> compilations, Tables tables)
    {
        var graph = new CallGraph(tables);
        foreach (var compilation in compilations)
        {
            foreach (var tree in compilation.SyntaxTrees)
                graph.Index(compilation.GetSemanticModel(tree), tree.GetRoot());
        }
        return graph;
    }

    /// <summary>Every scanned method body, in a stable order.</summary>
    public IEnumerable<(IMethodSymbol Method, MethodFacts Facts)> Methods => _facts
        .Select(pair => (pair.Key, pair.Value))
        .OrderBy(pair => pair.Key.ToDisplayString(), StringComparer.Ordinal);

    public MethodFacts? FactsOf(IMethodSymbol method) => _facts.GetValueOrDefault(method.OriginalDefinition);

    /// <summary>The method that handles an endpoint: a lambda, scanned here, or a method group.</summary>
    public IMethodSymbol Root(SemanticModel model, ExpressionSyntax handler)
    {
        if (handler is AnonymousFunctionExpressionSyntax lambda && model.GetSymbolInfo(lambda).Symbol is IMethodSymbol symbol)
        {
            _facts[symbol] = Scan(model, lambda);
            return symbol;
        }
        var info = model.GetSymbolInfo(handler);
        return (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) as IMethodSymbol
            ?? throw new ExtractionException($"cannot tell which method handles {handler} at {handler.GetLocation().GetLineSpan()}");
    }

    /// <summary>Every method reachable from <paramref name="start"/>, each with the shortest chain of calls to it.</summary>
    public IReadOnlyList<(IMethodSymbol Method, IReadOnlyList<IMethodSymbol> Path)> Reach(IMethodSymbol start)
    {
        var first = start.OriginalDefinition;
        var paths = new Dictionary<IMethodSymbol, IReadOnlyList<IMethodSymbol>>(SymbolEqualityComparer.Default) { [first] = [first] };
        var order = new List<IMethodSymbol> { first };
        var queue = new Queue<IMethodSymbol>([first]);
        while (queue.TryDequeue(out var method))
        {
            foreach (var next in Next(method))
            {
                if (paths.TryAdd(next, [.. paths[method], next]))
                {
                    order.Add(next);
                    queue.Enqueue(next);
                }
            }
        }
        return [.. order.Select(method => (method, paths[method]))];
    }

    /// <summary>The calls a method makes, or, for a member of an interface declared here, its implementations here.</summary>
    private IEnumerable<IMethodSymbol> Next(IMethodSymbol method)
    {
        if (method.ContainingType.TypeKind == TypeKind.Interface)
        {
            return _types
                .Where(type => type.AllInterfaces.Contains(method.ContainingType, SymbolEqualityComparer.Default))
                .Select(type => type.FindImplementationForInterfaceMember(method))
                .OfType<IMethodSymbol>()
                .Select(implementation => implementation.OriginalDefinition)
                .OrderBy(Name, StringComparer.Ordinal);
        }
        return FactsOf(method)?.Calls.OrderBy(Name, StringComparer.Ordinal) ?? Enumerable.Empty<IMethodSymbol>();
    }

    public static string Name(IMethodSymbol method) => method.MethodKind switch
    {
        MethodKind.AnonymousFunction => $"{method.ContainingSymbol.ContainingType?.Name}.{method.ContainingSymbol.Name} (lambda)",
        MethodKind.Constructor => $"{method.ContainingType.Name}..ctor",
        _ => $"{method.ContainingType.Name}.{method.Name}",
    };

    private void Index(SemanticModel model, SyntaxNode root)
    {
        foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(type) is INamedTypeSymbol symbol && !_types.Contains(symbol, SymbolEqualityComparer.Default))
                _types.Add(symbol);
        }
        foreach (var body in root.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(body) is IMethodSymbol method && (body.Body ?? (SyntaxNode?)body.ExpressionBody) is { } code)
                _facts[method.OriginalDefinition] = Scan(model, code);
        }
    }

    private MethodFacts Scan(SemanticModel model, SyntaxNode body)
    {
        var facts = new MethodFacts();
        foreach (var creation in body.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
        {
            if (model.GetTypeInfo(creation).Type is INamedTypeSymbol created)
                facts.Creates.TryAdd(created.OriginalDefinition, creation.GetLocation());
        }
        foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var info = model.GetSymbolInfo(invocation);
            if ((info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is not IMethodSymbol target)
                continue;
            var called = Called(target);
            if (called.Locations.Any(location => location.IsInSource))
                facts.Calls.Add(called);
            if (SinkOf(model, invocation, target) is { } sink)
                facts.Sinks.Add(sink);
        }
        // A mapped entity created in its module's code is a row its DbContext inserts: new Item(...) in TodoList.AddItem.
        var assembly = model.Compilation.AssemblyName ?? string.Empty;
        foreach (var (type, at) in facts.Creates)
        {
            if (_tables.Created(assembly, type.ToDisplayString()) is { } table)
                facts.Sinks.Add(new Sink("write", table, at));
        }
        return facts;
    }

    /// <summary>
    /// The method a call names. A member of a generic interface keeps its type arguments, so a call through
    /// <c>ICommandHandler&lt;CompleteItem.Command, ItemView&gt;</c> reaches that command's handler and no other.
    /// </summary>
    private static IMethodSymbol Called(IMethodSymbol target)
    {
        var method = target.ReducedFrom ?? target;
        return method.ContainingType is { TypeKind: TypeKind.Interface, IsGenericType: true } ? method : method.OriginalDefinition;
    }

    private Sink? SinkOf(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol target)
    {
        var type = target.ContainingType;
        if (type.ToDisplayString() == "System.Net.Mail.SmtpClient" && target.Name.StartsWith("Send", StringComparison.Ordinal))
            return new Sink("mail", "SMTP", invocation.GetLocation());
        if (type.OriginalDefinition.ToDisplayString() != "Microsoft.EntityFrameworkCore.DbSet<TEntity>" || !IsWrite(target.Name))
            return null;
        var entity = type.TypeArguments[0].ToDisplayString();
        var context = invocation.Expression is MemberAccessExpressionSyntax { Expression: var set } && model.GetSymbolInfo(set).Symbol is IPropertySymbol property
            ? property.ContainingType.ToDisplayString()
            : null;
        var table = context is null ? null : _tables.Of(context, entity);
        return new Sink("write", table ?? type.TypeArguments[0].Name, invocation.GetLocation());
    }

    private static readonly string[] Writes = ["Add", "AddAsync", "AddRange", "Update", "Remove", "RemoveRange"];

    private static bool IsWrite(string method) => Writes.Contains(method, StringComparer.Ordinal);
}
