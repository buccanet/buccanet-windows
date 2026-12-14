using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class JoinRequestsTests
{
    private static PendingJoin Request(string room, string id) => new(room, id, "dev-" + id, "Guest " + id, DeviceKind.Human, null);

    [Fact]
    public void LeavingARoomDropsEveryRequestOfIt()
    {
        var requests = new JoinRequests();
        requests.Replace([Request("launch", "1"), Request("launch", "2"), Request("other", "3")]);
        requests.ForgetRoom("launch");
        Assert.Equal(["3"], requests.All.Select(request => request.RequestId));
        Assert.Empty(requests.Of("launch"));
    }

    [Fact]
    public void ARequestComesOnceAndGoesWhenAnswered()
    {
        var requests = new JoinRequests();
        requests.Add(Request("launch", "1"));
        requests.Add(Request("launch", "1"));
        Assert.Single(requests.Of("launch"));
        requests.Close("1");
        Assert.Empty(requests.All);
    }
}
