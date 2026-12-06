namespace Bootstrap.Analyzers.Tests;

public sealed class OptionsValidatedOnStartTests
{
    // The options API, reduced to what the rule reads: the analyzer matches the types by their full names.
    private const string Options = """
        namespace Microsoft.Extensions.DependencyInjection
        {
            public interface IServiceCollection { }
            public static class OptionsServiceCollectionExtensions
            {
                public static Microsoft.Extensions.Options.OptionsBuilder<T> AddOptions<T>(this IServiceCollection services) where T : class => new();
                public static IServiceCollection AddOptions(this IServiceCollection services) => services;
            }
            public static class OptionsBuilderExtensions
            {
                public static Microsoft.Extensions.Options.OptionsBuilder<T> ValidateOnStart<T>(this Microsoft.Extensions.Options.OptionsBuilder<T> builder) where T : class => builder;
                public static Microsoft.Extensions.Options.OptionsBuilder<T> BindConfiguration<T>(this Microsoft.Extensions.Options.OptionsBuilder<T> builder, string section) where T : class => builder;
            }
        }
        namespace Microsoft.Extensions.Options
        {
            public class OptionsBuilder<T> where T : class
            {
                public OptionsBuilder<T> Validate(System.Func<T, bool> check) => this;
            }
        }
        sealed class Settings { public int Size { get; set; } }
        """;

    private static Task<string[]> Run(string body) =>
        AnalyzerRunner.DiagnosticIdsAsync(new OptionsValidatedOnStartAnalyzer(), $$"""
            using Microsoft.Extensions.DependencyInjection;
            {{Options}}
            static class Registration
            {
                static void Register(IServiceCollection services)
                {
                    {{body}}
                }
            }
            """);

    [Theory]
    [InlineData("services.AddOptions<Settings>();")]
    [InlineData("services.AddOptions<Settings>().BindConfiguration(\"Settings\");")]
    [InlineData("services.AddOptions<Settings>().Validate(s => s.Size > 0).BindConfiguration(\"Settings\");")]
    [InlineData("var builder = services.AddOptions<Settings>(); builder.ValidateOnStart();")]
    public async Task Options_without_ValidateOnStart_in_their_chain_are_reported(string body)
    {
        Assert.Equal(["OPT001"], await Run(body));
    }

    [Theory]
    [InlineData("services.AddOptions<Settings>().ValidateOnStart();")]
    [InlineData("services.AddOptions<Settings>().BindConfiguration(\"Settings\").Validate(s => s.Size > 0).ValidateOnStart();")]
    [InlineData("OptionsBuilderExtensions.ValidateOnStart(services.AddOptions<Settings>().BindConfiguration(\"Settings\"));")]
    [InlineData("services.AddOptions();")]
    public async Task Options_validated_on_start_and_other_calls_are_not_reported(string body)
    {
        Assert.Empty(await Run(body));
    }
}
