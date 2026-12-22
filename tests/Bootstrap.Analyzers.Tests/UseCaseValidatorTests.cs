using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers.Tests;

public sealed class UseCaseValidatorTests
{
    private const string Types = """
        using System;
        using System.Linq.Expressions;
        using System.Threading;
        using System.Threading.Tasks;
        using Bootstrap.BuildingBlocks.Results;
        using Bootstrap.BuildingBlocks.UseCases;
        using FluentValidation;
        namespace Bootstrap.BuildingBlocks.Results { public readonly struct Result<T> { public static implicit operator Result<T>(T value) => default; } }
        namespace Bootstrap.BuildingBlocks.UseCases
        {
            public interface ICommand<TValue> { }
            public interface IQuery<TValue> { }
            public static class ValidationRules
            {
                public static IRuleBuilderOptions<T, TField> Creates<T, TField, TValue>(this IRuleBuilder<T, TField> rule, Func<TField, Result<TValue>> create) => null!;
            }
        }
        namespace FluentValidation
        {
            public interface IRuleBuilder<T, out TProperty> { }
            public interface IRuleBuilderInitial<T, out TProperty> : IRuleBuilder<T, TProperty> { }
            public interface IRuleBuilderOptions<T, out TProperty> : IRuleBuilder<T, TProperty> { }
            public abstract class AbstractValidator<T>
            {
                public IRuleBuilderInitial<T, TProperty> RuleFor<TProperty>(Expression<Func<T, TProperty>> expression) => null!;
                public IRuleBuilderInitial<T, TProperty> RuleForEach<TProperty>(Expression<Func<T, TProperty>> expression) => null!;
            }
            public static class DefaultValidatorExtensions
            {
                public static IRuleBuilderOptions<T, TProperty> NotEmpty<T, TProperty>(this IRuleBuilder<T, TProperty> rule) => null!;
                public static IRuleBuilderOptions<T, TProperty> WithMessage<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, string message) => null!;
            }
        }
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { public int SaveChanges() => 0; public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(0); }
        }
        namespace Bootstrap.BuildingBlocks.Persistence
        {
            public static class AggregateSaves { public static Task<int> SaveAsync(this Microsoft.EntityFrameworkCore.DbContext db, CancellationToken ct) => db.SaveChangesAsync(ct); }
        }
        namespace Bootstrap.Modules.Todos.Persistence
        {
            public sealed class TodosDbContext : Microsoft.EntityFrameworkCore.DbContext
            {
                public Task<int> SaveOutsideAsync(CancellationToken ct) => SaveChangesAsync(ct);
            }
        }
        """;

    private static Task<string[]> Run(DiagnosticAnalyzer analyzer, string code, params string[] trueOptions) =>
        AnalyzerRunner.DiagnosticIdsAsync(analyzer, $"{Types}\n{code}", "Test", [], trueOptions);

    private static string Validator(string rules, string validated = "Command") => $$"""
        namespace Bootstrap.Modules.Todos.Features.Items.UseCases
        {
            internal sealed record Command(string Title) : ICommand<int>;
            internal sealed record Options(string Title);
            internal static class Title { public static Result<string> Create(string? value) => value ?? ""; }
            internal sealed class Validator : AbstractValidator<{{validated}}>
            {
                public Validator()
                {
                    {{rules}};
                }
            }
        }
        """;

    [Fact]
    public async Task A_validator_that_calls_the_factory_is_fine()
    {
        Assert.Empty(await Run(new UseCaseValidatorAnalyzer(), Validator("RuleFor(command => command.Title).Creates(Title.Create)")));
    }

    [Theory]
    [InlineData("RuleFor(command => command.Title).NotEmpty()", "NotEmpty")]
    [InlineData("RuleFor(command => command.Title).NotEmpty()", "RuleFor")]
    [InlineData("RuleFor(command => command.Title).Creates(Title.Create).WithMessage(\"Too long.\")", "WithMessage")]
    [InlineData("RuleForEach(command => command.Title).Creates(Title.Create)", "RuleForEach")]
    [InlineData("RuleFor(command => command.Title)", "RuleFor")]
    public async Task A_validator_that_writes_a_rule_of_its_own_is_reported(string rules, string method)
    {
        var diagnostics = await AnalyzerRunner.DiagnosticsAsync(new UseCaseValidatorAnalyzer(), $"{Types}\n{Validator(rules)}", "Test", [], []);

        Assert.All(diagnostics, diagnostic => Assert.Equal("CQS015", diagnostic.Id));
        Assert.Contains(diagnostics, diagnostic => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Contains($"calls '{method}'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_validator_of_something_else_than_a_request_may_use_any_rule()
    {
        Assert.Empty(await Run(new UseCaseValidatorAnalyzer(), Validator("RuleFor(options => options.Title).NotEmpty()", validated: "Options")));
    }

    [Fact]
    public async Task Test_code_may_use_any_rule()
    {
        Assert.Empty(await Run(new UseCaseValidatorAnalyzer(), Validator("RuleFor(command => command.Title).NotEmpty()"), "bootstrap_test_code"));
    }

    private static string Handler(string save) => $$"""
        namespace Bootstrap.Modules.Todos.Features.Items.UseCases
        {
            using Bootstrap.BuildingBlocks.Persistence;
            using Bootstrap.Modules.Todos.Persistence;
            internal sealed class Handler(TodosDbContext db)
            {
                public Task<int> HandleAsync(CancellationToken ct) => {{save}};
            }
        }
        """;

    [Fact]
    public async Task A_use_case_that_saves_with_SaveAsync_is_fine()
    {
        Assert.Empty(await Run(new UseCaseSaveAnalyzer(), Handler("db.SaveAsync(ct)")));
    }

    [Theory]
    [InlineData("db.SaveChangesAsync(ct)")]
    [InlineData("Task.FromResult(db.SaveChanges())")]
    public async Task A_use_case_that_calls_SaveChanges_is_reported(string save)
    {
        Assert.Equal(["CQS016"], await Run(new UseCaseSaveAnalyzer(), Handler(save)));
    }

    [Fact]
    public async Task SaveChanges_outside_a_use_case_is_fine()
    {
        Assert.Empty(await Run(new UseCaseSaveAnalyzer(), Handler("db.SaveOutsideAsync(ct)")));
    }
}
