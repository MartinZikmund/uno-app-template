namespace AppTemplate.Core.Services;

/// <summary>What a platform offers for sharing. Use <see cref="IShareService"/>, which picks what works.</summary>
public interface ISharePlatform
{
    /// <returns>False when there's no share sheet here.</returns>
    bool TryOpenShareSheet(ShareContent content);

    /// <returns>False when there's no clipboard here.</returns>
    bool TryCopy(string text);
}
