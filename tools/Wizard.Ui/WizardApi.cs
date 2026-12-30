using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace MZikmund.UnoApp.WizardUi;

/// <summary>The wizard server's endpoints, behind an interface so the view model can be tested without HTTP.</summary>
public interface IWizardApi
{
    Task<TemplateManifest> GetManifestAsync();

    Task<WizardInfo> GetInfoAsync();

    Task<CreateResponse> CreateAsync(CreateRequest request);
}

/// <param name="http">Without a timeout, because creating an app takes as long as it takes.</param>
/// <param name="loadTimeout">For the calls at the start, which should be quick.</param>
public sealed class WizardApi(HttpClient http, TimeSpan? loadTimeout = null) : IWizardApi
{
    private readonly TimeSpan _loadTimeout = loadTimeout ?? TimeSpan.FromSeconds(100);

    public async Task<TemplateManifest> GetManifestAsync() =>
        await LoadAsync(PreviewSite.ManifestPath, WizardJsonContext.Default.TemplateManifest)
        ?? throw new InvalidDataException("The server returned an empty manifest.");

    public async Task<WizardInfo> GetInfoAsync() =>
        await LoadAsync(PreviewSite.InfoPath, WizardJsonContext.Default.WizardInfo)
        ?? throw new InvalidDataException("The server returned no info.");

    public async Task<CreateResponse> CreateAsync(CreateRequest request)
    {
        using var response = await http.PostAsJsonAsync("api/create", request, WizardJsonContext.Default.CreateRequest);
        return await response.Content.ReadFromJsonAsync(WizardJsonContext.Default.CreateResponse)
            ?? new CreateResponse(false, $"The server answered {(int)response.StatusCode} with no details.", null);
    }

    private async Task<T?> LoadAsync<T>(string path, JsonTypeInfo<T> type)
    {
        using CancellationTokenSource limit = new(_loadTimeout);
        try
        {
            return await http.GetFromJsonAsync(path, type, limit.Token);
        }
        catch (OperationCanceledException exception) when (limit.IsCancellationRequested)
        {
            throw new TimeoutException($"No answer after {_loadTimeout.TotalSeconds:0} seconds.", exception);
        }
    }
}
