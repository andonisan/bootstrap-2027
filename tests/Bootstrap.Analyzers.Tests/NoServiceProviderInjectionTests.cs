namespace Bootstrap.Analyzers.Tests;

public sealed class NoServiceProviderInjectionTests
{
    private static Task<string[]> Run(string source, bool compositionRoot = false) =>
        AnalyzerRunner.DiagnosticIdsAsync(new NoServiceProviderInjectionAnalyzer(), source, compositionRoot);

    [Theory]
    [InlineData("class C { public C(System.IServiceProvider services) { } }")]
    [InlineData("class C(System.IServiceProvider services) { public object S => services; }")]
    [InlineData("record R(System.IServiceProvider Services);")]
    [InlineData("interface IKeyed : System.IServiceProvider { } class C { public C(IKeyed services) { } }")]
    public async Task A_constructor_that_takes_a_service_provider_is_reported(string source)
    {
        Assert.Equal(["BOOT001"], await Run(source));
    }

    [Theory]
    [InlineData("class C { public C(System.IFormatProvider provider) { } }")]
    [InlineData("class C { public void M(System.IServiceProvider services) { } }")]
    [InlineData("class C { }")]
    public async Task Other_parameters_and_methods_are_not_reported(string source)
    {
        Assert.Empty(await Run(source));
    }

    [Fact]
    public async Task Composition_root_code_may_take_a_service_provider()
    {
        Assert.Empty(await Run("class C(System.IServiceProvider services) { public object S => services; }", compositionRoot: true));
    }
}
