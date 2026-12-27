using Backplane.Host.Authentication.Password;

namespace Backplane.Host.Tests.Authentication.Password;

public sealed class HashPasswordCommandTests
{
    [Fact]
    public async Task RunAsync_WithPassword_WritesAHashThatMatchesIt()
    {
        await using var output = new StringWriter();

        var exitCode = await HashPasswordCommand.RunAsync("test-only-password", "test-only-password", output, TextWriter.Null);

        var hash = output.ToString().Trim();
        Assert.Equal(0, exitCode);
        Assert.True(PasswordHash.IsWellFormed(hash));
        Assert.True(PasswordHash.Matches(hash, "test-only-password"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("test-only-password", "test-only-pasword")]
    public async Task RunAsync_WhenEmptyOrNotRepeatedExactly_FailsWithoutOutput(string? password, string? repeated)
    {
        await using var output = new StringWriter();

        var exitCode = await HashPasswordCommand.RunAsync(password, repeated, output, TextWriter.Null);

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
    }
}
