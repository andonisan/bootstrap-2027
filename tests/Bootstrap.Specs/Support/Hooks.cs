using Reqnroll;

namespace Bootstrap.Specs.Support;

[Binding]
public static class Hooks
{
    private static SpecsApp? s_app;

    public static SpecsApp App => s_app ?? throw new InvalidOperationException("The server starts in the BeforeTestRun hook.");

    [BeforeTestRun]
    public static void Start()
    {
        s_app = new SpecsApp();
        _ = s_app.Services;
    }

    [AfterTestRun]
    public static async Task StopAsync()
    {
        if (s_app is not null)
            await s_app.DisposeAsync();
    }
}
