namespace Bootstrap.AppHost;

/// <summary>The fixed SQL Server tag of every run, never <c>latest</c>; <c>scripts/verify.mjs</c> reads it for the functional tests.</summary>
public static class SqlServerImage
{
    public const string Tag = "2022-CU27-ubuntu-22.04";
}
