using Buccanet.Windows.Core;
using Xunit;

namespace Buccanet.Windows.Tests;

/// <summary>The Windows session against a live relay: DPAPI storage, the Rust core, a room and a message.</summary>
public class SessionTests
{
    [Fact]
    public async Task DeviceRoomAndMessageRoundTrip()
    {
        var directory = Path.Combine(Path.GetTempPath(), "buccanet-test-" + Guid.NewGuid());
        var session = new Session(new SecureStore(directory), action => action());
        await session.CreateDeviceAsync("Windows Tester");
        var room = await session.CreateRoomAsync("Windows room", approval: true);
        await session.SendAsync(room.RoomId, "Hello from Windows");
        Assert.Equal("Hello from Windows", session.Messages[room.RoomId].Last().Text);

        var restored = new Session(new SecureStore(directory), action => action());
        await restored.OpenAsync();
        Assert.Equal(session.DeviceId, restored.DeviceId);
        Assert.Contains(restored.Rooms, candidate => candidate.RoomId == room.RoomId);
    }
}
