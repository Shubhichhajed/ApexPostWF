using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed class BranchCatalogService
{
    public async Task<IReadOnlyList<BranchLocation>> GetBranchesAsync(CancellationToken cancellationToken = default)
    {
        await using var stream = await FileSystem.OpenAppPackageFileAsync("branches.json");
        return await JsonSerializer.DeserializeAsync<List<BranchLocation>>(stream,
            new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken) ?? [];
    }
}
