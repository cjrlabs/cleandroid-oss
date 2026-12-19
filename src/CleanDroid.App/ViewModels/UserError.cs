using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;

namespace CleanDroid.App.ViewModels;

/// <summary>
/// An error as the user sees it everywhere in the app: what happened (the operation's own sentence),
/// what to do (from the cause, when we know it) and the technical text folded away.
/// Rendered by the shared template in App.axaml.
/// </summary>
public sealed record UserError(string Message, string? Hint, string? Details)
{
    public bool HasHint => !string.IsNullOrEmpty(Hint);

    public bool HasDetails => !string.IsNullOrEmpty(Details);

    /// <param name="message">What failed, in the words of the operation.</param>
    /// <param name="error">The exception; its type adds a "what to do" line.</param>
    public static UserError From(string message, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        string? hint = error switch
        {
            AdbException => Strings.ErrorHintAdb,
            HttpRequestException or TaskCanceledException => Strings.ErrorHintNetwork,
            UnauthorizedAccessException => Strings.ErrorHintNoAccess,
            _ => null,
        };
        return new UserError(message, hint, $"{error.GetType().Name}: {error.Message}");
    }
}
