namespace AppTemplate.Models;

public record AppConfig
{
    public string? Environment { get; init; }

    //#if (rating)
    /// <summary>Numeric Apple ID from App Store Connect. "Rate this app" is hidden on Apple devices without it.</summary>
    public string? AppStoreId { get; init; }

    /// <summary>12-character Store ID from Partner Center. "Rate this app" is hidden on Windows without it.</summary>
    public string? MicrosoftStoreId { get; init; }

    //#endif
    /// <summary>Address of the privacy policy, shown under Settings. Leave empty to hide it.</summary>
    public string? PrivacyPolicyUrl { get; init; }

    /// <summary>GitHub repository URL shown under Settings. Leave empty to hide it.</summary>
    public string? RepositoryUrl { get; init; }
}
