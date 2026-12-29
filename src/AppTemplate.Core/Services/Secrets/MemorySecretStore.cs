namespace AppTemplate.Core.Services.Secrets;

/// <summary>For systems without a safe place: better to sign in again than to write a token into a readable file.</summary>
public sealed class MemorySecretStore : SecretStoreBase
{
    private readonly Dictionary<string, string> _secrets = [];

    public override bool IsPersistent => false;

    protected override string? Read(string name) => _secrets.GetValueOrDefault(name);

    protected override void Write(string name, string value) => _secrets[name] = value;

    protected override void Delete(string name) => _secrets.Remove(name);
}
