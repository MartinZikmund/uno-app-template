namespace AppTemplate.Core.Services.Secrets;

/// <summary>The system's store failed. The inner exception says how. Neither contains the secret.</summary>
public sealed class SecretStoreException(string message, Exception innerException) : Exception(message, innerException);
