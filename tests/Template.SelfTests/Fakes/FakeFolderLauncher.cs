using AppTemplate.Services;

namespace Template.SelfTests.Fakes;

/// <summary>Only here to satisfy the view model's constructor.</summary>
internal sealed class FakeFolderLauncher : IFolderLauncher
{
    public bool IsSupported => false;

    public Task<bool> OpenAsync(string path) => Task.FromResult(false);
}
