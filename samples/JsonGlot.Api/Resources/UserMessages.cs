using JsonGlot;

namespace JsonGlot.Api.Resources;

/// <summary>Messages returned by the user endpoints.</summary>
public sealed record UserMessages : ITranslateResource
{
    /// <summary>Describes a user that could not be found.</summary>
    public required string UserNotFound { get; init; }

    /// <summary>Describes a duplicate registration.</summary>
    public required string UserAlreadyExists { get; init; }

    /// <summary>Describes an invalid password.</summary>
    public required string InvalidPassword { get; init; }

    /// <summary>Contains a placeholder for an invalid email address.</summary>
    [FormatArguments(1)]
    public required string InvalidEmail { get; init; }

    /// <summary>Inserts an address into the translated message.</summary>
    public string FormatInvalidEmail(string email)
    {
        return string.Format(InvalidEmail, email);
    }
}
