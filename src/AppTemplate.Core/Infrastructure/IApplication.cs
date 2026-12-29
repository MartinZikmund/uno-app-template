namespace AppTemplate.Core.Infrastructure;

public interface IApplication
{
    ApplicationTheme RequestedTheme { get; }

    ResourceDictionary Resources { get; }

    string AppVersion { get; }

    /// <summary>Address of the privacy policy as configured, so it can be empty or invalid.</summary>
    string? PrivacyPolicyUrl { get; }

    //#if (worktreeIdentity)
    /// <summary>
    /// Name of the git worktree this build came from, or <see langword="null"/> for the main
    /// checkout. Dev-channel worktree builds carry their own package identity so they can run
    /// side by side; this is how the app reports which one it is.
    /// </summary>
    string? WorktreeName { get; }

    //#endif
    /// <summary>
    /// Opens a link in the app the system uses for it. Returns <see langword="false"/> when nothing opened, and can
    /// throw, as it does on Linux without <c>xdg-open</c>.
    /// </summary>
    Task<bool> OpenLinkAsync(Uri link);

    void Exit();
}
