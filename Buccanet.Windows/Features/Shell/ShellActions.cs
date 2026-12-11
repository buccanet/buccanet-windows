using Buccanet.Windows.Localization;

namespace Buccanet.Windows.Features.Shell;

/// <summary>Runs what the person asked for and words a failure from its stable code, so no action fails silently.</summary>
public static class ShellActions
{
    public static async void Try(this ShellContext context, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception error)
        {
            context.ShowNotice(Strings.Failure(error));
        }
    }
}
