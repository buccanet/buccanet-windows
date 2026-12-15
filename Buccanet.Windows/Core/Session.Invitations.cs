using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// Invitations from people who are not contacts: held by the core until the person answers. A contact's invitation is
/// joined at once by the core and never waits here.
/// </summary>
public sealed partial class Session
{
    /// <summary>The invitations waiting for an answer, in the order they came.</summary>
    public List<Invitation> Invitations { get; } = new();

    public event Action? InvitationsChanged;

    /// <summary>Reads the invitations the device holds, as it opens.</summary>
    private async Task LoadInvitationsAsync()
    {
        var held = await Client.Invitations();
        _onUi(() =>
        {
            Invitations.Clear();
            Invitations.AddRange(held);
            InvitationsChanged?.Invoke();
        });
    }

    private void Invited(Invitation invitation) => _onUi(() =>
    {
        if (Invitations.Any(held => held.LetterId == invitation.LetterId)) return;
        Invitations.Add(invitation);
        InvitationsChanged?.Invoke();
    });

    /// <summary>
    /// Accepts an invitation, which asks to join its room, or declines it; either way it stops waiting. An invitation
    /// to a room or chat that is gone, whose link expired or no longer leads anywhere, is cleared by the core and the
    /// person reads that it no longer exists.
    /// </summary>
    public async Task AnswerAsync(Invitation invitation, bool accept)
    {
        var notice = accept ? "NoticeJoinRequested" : null;
        try
        {
            if (accept) await Client.AcceptInvitation(invitation.LetterId);
            else await Client.DeclineInvitation(invitation.LetterId);
        }
        catch (BuccanetException error) when (Failures.Code(error) is Failures.InviteExpired or Failures.NotFound)
        {
            notice = invitation.Direct ? "InvitationChatGone" : "InvitationRoomGone";
        }
        catch (Exception) when (accept)
        {
            // Offline, or refused for a passing reason: the core keeps the invitation, and the list shows what it holds.
            await LoadInvitationsAsync();
            throw;
        }
        if (accept) await ReloadWaitingAsync();
        _onUi(() =>
        {
            Invitations.RemoveAll(held => held.LetterId == invitation.LetterId);
            InvitationsChanged?.Invoke();
            if (notice is not null) Notice?.Invoke(Core.Notice.Of(notice));
        });
    }
}
