using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>What a bubble offers for how far its message got.</summary>
public static class DeliveryStates
{
    /// <summary>A message of the person the relay refused: the bubble says Not sent and offers Retry and Discard.</summary>
    public static bool OffersRetry(ChatMessage message) => message.Own && message.Delivery == Delivery.Failed;
}
