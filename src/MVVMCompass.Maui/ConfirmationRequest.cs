namespace MVVMCompass;

/// <summary>The text and button labels for a native yes/no confirmation.</summary>
public sealed record ConfirmationRequest(string Title, string Message, string Accept, string Cancel);
