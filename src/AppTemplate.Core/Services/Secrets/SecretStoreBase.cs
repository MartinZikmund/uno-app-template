namespace AppTemplate.Core.Services.Secrets;

/// <summary>What every store shares: one call at a time, off the UI thread, and one kind of exception.</summary>
public abstract class SecretStoreBase : ISecretStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public virtual bool IsPersistent => true;

    public async Task<string?> GetAsync(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        string? value = null;
        await RunAsync(() => value = Read(name), $"Couldn't read the secret '{name}'.").ConfigureAwait(false);
        return value;
    }

    public Task SetAsync(string name, string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(value);

        return RunAsync(() => Write(name, value), $"Couldn't save the secret '{name}'.");
    }

    public Task RemoveAsync(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        return RunAsync(() => Delete(name), $"Couldn't remove the secret '{name}'.");
    }

    /// <returns>Null when there's no such secret.</returns>
    protected abstract string? Read(string name);

    protected abstract void Write(string name, string value);

    protected abstract void Delete(string name);

    private async Task RunAsync(Action work, string failure)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Android's Keystore can be slow, and macOS may ask the user first.
            await Task.Run(work).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw new SecretStoreException(failure, ex);
        }
        finally
        {
            _gate.Release();
        }
    }
}
