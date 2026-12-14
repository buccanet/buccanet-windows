using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class DeliveryStatesTests
{
    [Fact]
    public void OnlyARefusedMessageOfThePersonOffersRetryAndDiscard()
    {
        var mine = Message("1", 0, "", own: true);
        Assert.True(DeliveryStates.OffersRetry(mine with { Delivery = Delivery.Failed }));
        Assert.False(DeliveryStates.OffersRetry(mine with { Delivery = Delivery.Pending }));
        Assert.False(DeliveryStates.OffersRetry(mine with { Delivery = Delivery.Sent }));
        Assert.False(DeliveryStates.OffersRetry(Message("2", 0, "") with { Delivery = Delivery.Failed }));
    }

    [Fact]
    public void ReceiptsLeaveARefusedMessageRefused()
    {
        var loaded = new LoadedMessages();
        loaded.Upsert(Message("1", 4, "", own: true) with { Delivery = Delivery.Failed }, force: true);
        Assert.False(loaded.ApplyDelivery(deliveredSeq: 9, readSeq: 9));
        Assert.Equal(Delivery.Failed, loaded.Find("1")!.Delivery);
    }
}
