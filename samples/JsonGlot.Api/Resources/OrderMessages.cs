using JsonGlot;

namespace JsonGlot.Api.Resources;

/// <summary>Order messages from OrderMessages.culture.json.</summary>
public sealed record OrderMessages(string OrderNotFound, string OrderCancelled) : ITranslateResource;
