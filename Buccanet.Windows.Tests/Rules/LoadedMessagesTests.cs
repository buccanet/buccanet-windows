using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class LoadedMessagesTests
{
    private static LoadedMessages Window(bool moreBefore, params ChatMessage[] messages)
    {
        var loaded = new LoadedMessages();
        loaded.Reset(new MessagePage(messages, moreBefore), gapAfter: false);
        return loaded;
    }

    [Fact]
    public void AnOutboxMessageTakesItsPlaceInTheLogOnceSent()
    {
        var loaded = Window(false, Message("1", 1, ""));
        var pending = Message("p", 0, "", own: true) with { Delivery = Delivery.Pending };
        loaded.Upsert(pending);
        loaded.Upsert(Message("2", 2, ""));
        Assert.Equal(["1", "2", "p"], loaded.Ordered.Select(m => m.Id));
        loaded.Upsert(pending with { Seq = 3, Delivery = Delivery.Sent });
        Assert.Equal(["1", "2", "p"], loaded.Ordered.Select(m => m.Id));
        Assert.Equal(Delivery.Sent, loaded.Find("p")?.Delivery);
    }

    [Fact]
    public void OlderMessagesComeBeforeAndUnloadedOnesStayOut()
    {
        var loaded = Window(true, Message("5", 5, ""), Message("6", 6, ""));
        Assert.False(loaded.Upsert(Message("2", 2, "")));
        loaded.Prepend(new MessagePage([Message("3", 3, ""), Message("4", 4, "")], false));
        Assert.Equal(["3", "4", "5", "6"], loaded.Ordered.Select(m => m.Id));
        Assert.False(loaded.MoreBefore);
    }

    [Fact]
    public void TicksRiseAndNeverFall()
    {
        var loaded = Window(false, Message("1", 1, "", own: true), Message("2", 2, "", own: true), Message("3", 3, "", own: true));
        loaded.ApplyDelivery(deliveredSeq: 2, readSeq: 1);
        Assert.Equal([Delivery.Read, Delivery.Delivered, Delivery.Sent], loaded.Ordered.Select(m => m.Delivery!.Value));
        loaded.ApplyDelivery(deliveredSeq: 1, readSeq: 0);
        Assert.Equal(Delivery.Read, loaded.Find("1")?.Delivery);
    }

    [Fact]
    public void RemovedMessagesLeaveTheWindow()
    {
        var loaded = Window(false, Message("1", 1, ""), Message("2", 2, ""));
        Assert.True(loaded.Remove(["1"]));
        Assert.Equal(["2"], loaded.Ordered.Select(m => m.Id));
    }
}
