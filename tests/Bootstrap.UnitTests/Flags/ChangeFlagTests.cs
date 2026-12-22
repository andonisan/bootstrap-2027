using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags.Domain;
using Bootstrap.Modules.Flags.Features.Flags.UseCases;

namespace Bootstrap.UnitTests.Flags;

public sealed class ChangeFlagTests
{
    private static ChangeFlag.Command For(string key) => new(key, "On", null, null, null, "\"AAAAAAAAB9E=\"");

    [Fact]
    public void The_span_is_tagged_with_the_flag_key_once_it_is_a_key()
    {
        Assert.Equal(FlagKey.Create("hide-completed").OrThrow(), For("hide-completed").Flag);
    }

    [Theory]
    [InlineData("Ana Lopez")]
    [InlineData("ana@example.com")]
    public void The_span_is_not_tagged_with_text_that_is_not_a_key(string key)
    {
        Assert.Null(For(key).Flag);
    }
}
