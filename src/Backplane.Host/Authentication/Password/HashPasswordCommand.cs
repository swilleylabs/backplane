using System.Text;

namespace Backplane.Host.Authentication.Password;

/// <summary>
/// <c>hash-password</c>: turns a password into the value for the PasswordHash setting. The password is read from
/// the terminal or standard input, never from an argument, which would end up in the shell's history.
/// </summary>
internal static class HashPasswordCommand
{
    public const string Name = "hash-password";

    public static async Task<int> RunAsync()
    {
        if (Console.IsInputRedirected)
        {
            return await RunAsync(Console.In, Console.Out, Console.Error);
        }

        await Console.Error.WriteAsync("Password: ");
        using var typed = new StringReader(ReadHidden());
        await Console.Error.WriteLineAsync();
        return await RunAsync(typed, Console.Out, Console.Error);
    }

    internal static async Task<int> RunAsync(TextReader input, TextWriter output, TextWriter error)
    {
        var password = await input.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(password))
        {
            await error.WriteLineAsync("The password must not be empty.");
            return 1;
        }

        await output.WriteLineAsync(PasswordHash.Create(password));
        return 0;
    }

    private static string ReadHidden()
    {
        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        return password.ToString();
    }
}
