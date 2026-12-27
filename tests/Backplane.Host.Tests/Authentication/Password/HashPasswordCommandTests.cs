using Backplane.Host.Authentication.Password;

namespace Backplane.Host.Tests.Authentication.Password;

public sealed class HashPasswordCommandTests
{
    [Fact]
    public async Task RunAsync_WithPassword_WritesAHashThatMatchesIt()
    {
        using var input = new StringReader("test-only-password\n");
        await using var output = new StringWriter();

        var exitCode = await HashPasswordCommand.RunAsync(input, output, TextWriter.Null);

        var hash = output.ToString().Trim();
        Assert.Equal(0, exitCode);
        Assert.True(PasswordHash.IsWellFormed(hash));
        Assert.True(PasswordHash.Matches(hash, "test-only-password"));
    }

    [Fact]
    public async Task RunAsync_WithEmptyInput_FailsWithoutOutput()
    {
        using var input = new StringReader("\n");
        await using var output = new StringWriter();

        var exitCode = await HashPasswordCommand.RunAsync(input, output, TextWriter.Null);

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
    }
}
