using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class LeavingAloneTests
{
    private static MemberInfo Member(string id, bool own) => new(id, id, DeviceKind.Human, true, "p-" + id, null, false, own, false, true);

    [Fact]
    public void OnlyARoomWhoseSingleMemberIsThisDeviceIsDeletedOnLeaving()
    {
        Assert.True(RoomRules.Alone(Room() with { Members = [Member("ada-laptop", own: true)] }));
        Assert.False(RoomRules.Alone(Room() with { Members = [Member("ada-laptop", own: true), Member("ada-phone", own: true)] }));
        Assert.False(RoomRules.Alone(Room() with { Members = [Member("ada-laptop", own: true), Member("grace", own: false)] }));
    }
}
