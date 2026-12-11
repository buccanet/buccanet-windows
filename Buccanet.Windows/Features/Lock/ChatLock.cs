using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Windows.Security.Credentials.UI;

namespace Buccanet.Windows.Features.Lock;

/// <summary>
/// Locked rooms open only after Windows Hello confirms the person, with a face, a fingerprint or the device PIN.
/// The prompt belongs to this window, so it shows above it.
/// </summary>
public static class ChatLock
{
    public static async Task<bool> VerifyAsync(ShellContext context, string reasonKey)
    {
        var availability = await UserConsentVerifier.CheckAvailabilityAsync();
        if (availability != UserConsentVerifierAvailability.Available)
        {
            context.ShowNotice(Strings.Get("LockUnavailable"));
            return false;
        }
        var result = await UserConsentVerifierInterop.RequestVerificationForWindowAsync(context.WindowHandle, Strings.Get(reasonKey));
        return result == UserConsentVerificationResult.Verified;
    }
}
