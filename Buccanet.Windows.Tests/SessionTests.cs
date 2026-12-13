using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Xunit;

namespace Buccanet.Windows.Tests;

/// <summary>The Windows session against a live relay: DPAPI storage, the Rust core, the outbox and a reopened device.</summary>
public class SessionTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task AQueuedTextShowsAtOnceIsSentAndTheDeviceReopensOnItsState()
    {
        var directory = Path.Combine(Path.GetTempPath(), "buccanet-test-" + Guid.NewGuid());
        var session = new Session(new SecureStore(directory), action => action());
        var sent = new TaskCompletionSource<ChatMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Received += clientEvent =>
        {
            if (clientEvent is ClientEvent.Outgoing { OutgoingMessage.Delivery: Delivery.Sent } outgoing) sent.TrySetResult(outgoing.OutgoingMessage);
        };
        await session.CreateDeviceAsync("Windows Tester");
        var room = await session.CreateRoomAsync("Windows room", approval: true);

        var pending = await session.Client.QueueText(room.RoomId, "  Hello from Windows\nwith a second line ");
        Assert.Equal(Delivery.Pending, pending.Delivery);
        var message = await sent.Task.WaitAsync(Patience);
        Assert.Equal(pending.Id, message.Id);
        Assert.True(message.Seq > 0);
        var page = await session.Client.MessagesPage(room.RoomId, null, 50);
        Assert.Contains(page.Messages, m => m.Id == pending.Id && m.Text == "  Hello from Windows\nwith a second line ");

        await session.Client.SetDraft(room.RoomId, "half written", null);
        await session.RefreshRoomsAsync();
        Assert.Equal("half written", session.Rooms.Find(room.RoomId)?.Draft);

        var restored = new Session(new SecureStore(directory), action => action());
        await restored.OpenAsync();
        Assert.Equal(session.DeviceId, restored.DeviceId);
        Assert.Contains(restored.Rooms.All, candidate => candidate.RoomId == room.RoomId);
    }
}
