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
            var password = await Console.In.ReadLineAsync();
            return await RunAsync(password, password, Console.Out, Console.Error);
        }

        // Typed blind, so asked twice: a typo would otherwise only show up when sign-in fails.
        var typed = await PromptAsync("Password: ");
        var repeated = await PromptAsync("Repeat password: ");
        return await RunAsync(typed, repeated, Console.Out, Console.Error);
    }

    internal static async Task<int> RunAsync(string? password, string? repeated, TextWriter output, TextWriter error)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            await error.WriteLineAsync("The password must not be empty.");
            return 1;
        }

        if (password != repeated)
        {
            await error.WriteLineAsync("The passwords don't match.");
            return 1;
        }

        await output.WriteLineAsync(PasswordHash.Create(password));
        return 0;
    }

    private static async Task<string> PromptAsync(string prompt)
    {
        await Console.Error.WriteAsync(prompt);
        var typed = ReadHidden();
        await Console.Error.WriteLineAsync();
        return typed;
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
