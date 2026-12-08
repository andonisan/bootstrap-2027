using System.Reflection;
using System.Text.Json;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;
using Bootstrap.BuildingBlocks.UseCases;
using ArchType = ArchUnitNET.Domain.IType;
using ArchUnitNET.Domain.Extensions;

namespace Bootstrap.ArchitectureTests;

public sealed class UseCaseTests
{
    private static readonly ArchUnitNET.Domain.Architecture Architecture =
        new ArchLoader().LoadAssemblies([.. Modules.Assemblies]).Build();

    private static IEnumerable<Type> UseCases => Modules.Assemblies.SelectMany(UseCaseExtensions.UseCasesOf);

    [Fact]
    public void Every_handler_is_named_Handler_and_nested_in_a_use_case_under_Features()
    {
        var misplaced = Modules.Assemblies.SelectMany(UseCaseExtensions.HandlersOf)
            .Select(pair => pair.Handler)
            .Where(handler => handler.Name != "Handler"
                || handler.DeclaringType is not { } useCase || !typeof(IUseCase).IsAssignableFrom(useCase)
                || !InUseCasesNamespace(useCase))
            .Select(handler => handler.FullName);

        Assert.Empty(misplaced);
    }

    [Fact]
    public void Every_use_case_is_in_a_UseCases_namespace_and_has_its_span_in_the_telemetry_catalog()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "telemetry-catalog.json")));
        var spans = catalog.RootElement.GetProperty("spans").EnumerateArray().Select(span => span.GetString()).ToHashSet(StringComparer.Ordinal);
        var names = UseCases.Select(useCase => (useCase, name: useCase.GetCustomAttribute<UseCaseAttribute>()?.Name)).ToArray();

        Assert.Empty(names.Where(pair => !InUseCasesNamespace(pair.useCase)).Select(pair => pair.useCase.FullName));
        Assert.Empty(names.Where(pair => pair.name is null || !spans.Contains(pair.name)).Select(pair => pair.useCase.FullName));
        Assert.Equal(names.Length, names.Select(pair => pair.name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void A_use_case_uses_no_type_of_another_use_case()
    {
        var crossings = Architecture.Types
            .Select(type => (type, slice: SliceOf(type)))
            .Where(pair => pair.slice is not null)
            .SelectMany(pair => pair.type.Dependencies
                .Select(dependency => SliceOf(dependency.Target))
                .Where(target => target is not null && target != pair.slice)
                .Select(target => $"{pair.slice} -> {target}"))
            .Distinct(StringComparer.Ordinal);

        Assert.Empty(crossings);
    }

    [Fact]
    public void A_use_case_validator_asks_the_value_object_and_writes_no_rule_of_its_own()
    {
        var ownRules = Architecture.Types
            .Where(type => SliceOf(type) is not null && Normalized(type).Contains("/Validator", StringComparison.Ordinal))
            .Where(type => type.Dependencies.Any(dependency => dependency.Target.FullName == "FluentValidation.DefaultValidatorExtensions"))
            .Select(Normalized);

        Assert.Empty(ownRules);
    }

    [Fact]
    public void A_module_changes_its_rows_through_an_aggregate_and_never_in_bulk()
    {
        var bulk = Architecture.Types
            .SelectMany(type => type.GetCalledMethods()
                .Where(method => method.Name.StartsWith("ExecuteUpdate", StringComparison.Ordinal) || method.Name.StartsWith("ExecuteDelete", StringComparison.Ordinal))
                .Select(method => $"{Normalized(type)} calls {method.Name}"))
            .Distinct(StringComparer.Ordinal);

        Assert.Empty(bulk);
    }

    private static string? SliceOf(ArchType type)
    {
        var slices = UseCases.Select(useCase => useCase.FullName!.Replace('+', '/')).ToArray();
        return slices.FirstOrDefault(slice => Normalized(type) == slice || Normalized(type).StartsWith(slice + "/", StringComparison.Ordinal));
    }

    private static bool InUseCasesNamespace(Type useCase) =>
        useCase.Namespace is { } ns && ns.StartsWith(Modules.Prefix, StringComparison.Ordinal) && ns.Contains(".Features.", StringComparison.Ordinal)
        && ns.EndsWith(".UseCases", StringComparison.Ordinal);

    private static string Normalized(ArchType type) => type.FullName.Replace('+', '/');
}
