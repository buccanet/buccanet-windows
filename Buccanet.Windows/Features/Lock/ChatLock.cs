using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Windows.Security.Credentials.UI;

namespace Buccanet.Windows.Features.Lock;

/// <summary>
/// Locked rooms open only after Windows Hello confirms the person, with a face, a fingerprint or the device PIN.
/// The prompt belongs to this window, so it shows above it. A machine without Hello can be given its answer at
/// launch, which takes the same path from there.
/// </summary>
public static class ChatLock
{
    public static async Task<bool> VerifyAsync(ShellContext context, string reasonKey)
    {
        var answer = await AnswerAsync(context, reasonKey);
        switch (answer)
        {
            case UserConsentVerificationResult.Verified:
                return true;
            case UserConsentVerificationResult.Canceled:
                return false;
            case UserConsentVerificationResult.DeviceNotPresent or UserConsentVerificationResult.NotConfiguredForUser or UserConsentVerificationResult.DisabledByPolicy:
                context.ShowNotice(Strings.Get("LockUnavailable"));
                return false;
            default:
                context.ShowNotice(Strings.Get("LockNotConfirmed"));
                return false;
        }
    }

    private static async Task<UserConsentVerificationResult> AnswerAsync(ShellContext context, string reasonKey)
    {
        if (LaunchOptions.HelloAnswer is { } scripted) return Scripted(scripted);
        var availability = await UserConsentVerifier.CheckAvailabilityAsync();
        if (availability != UserConsentVerifierAvailability.Available) return UserConsentVerificationResult.DeviceNotPresent;
        return await UserConsentVerifierInterop.RequestVerificationForWindowAsync(context.WindowHandle, Strings.Get(reasonKey));
    }

    private static UserConsentVerificationResult Scripted(string answer) => answer switch
    {
        "verified" => UserConsentVerificationResult.Verified,
        "canceled" => UserConsentVerificationResult.Canceled,
        _ => UserConsentVerificationResult.RetriesExhausted,
    };
}
