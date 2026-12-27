using JsonGlot;

namespace JsonGlot.Api.Resources;

/// <summary>Payment messages from PaymentMessages.culture.json.</summary>
public sealed class PaymentMessages : ITranslateResource
{
    /// <summary>Describes a declined payment.</summary>
    public string PaymentRejected { get; private set; } = string.Empty;

    /// <summary>Describes a payment that exceeds the available balance.</summary>
    public string InsufficientFunds { get; private set; } = string.Empty;
}
