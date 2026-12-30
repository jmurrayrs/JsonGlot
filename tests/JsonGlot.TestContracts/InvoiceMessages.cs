namespace JsonGlot.TestContracts;

// The test host references this project without directly using any of its types.
internal sealed record InvoiceMessages(string Title) : ITranslateResource;
