using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed class LocalOperationsStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _recordsPath = Path.Combine(FileSystem.AppDataDirectory, "intake-records.json");
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public async Task<IReadOnlyList<IntakeRecord>> GetIntakesAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_recordsPath)) { return []; }
            await using var stream = File.OpenRead(_recordsPath);
            return await JsonSerializer.DeserializeAsync<List<IntakeRecord>>(stream, _json, cancellationToken) ?? [];
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<IntakeRecord>> GetIntakesForDayAsync(DateOnly day, CancellationToken cancellationToken = default) =>
        (await GetIntakesAsync(cancellationToken)).Where(record => DateOnly.FromDateTime(record.ReceivedAt.LocalDateTime) == day)
            .OrderBy(record => record.ReceivedAt).ToList();

    public async Task SaveIntakeAsync(IntakeRecord record, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            List<IntakeRecord> records;
            if (File.Exists(_recordsPath))
            {
                await using var input = File.OpenRead(_recordsPath);
                records = await JsonSerializer.DeserializeAsync<List<IntakeRecord>>(input, _json, cancellationToken) ?? [];
            }
            else { records = []; }
            records.Add(record);
            Directory.CreateDirectory(Path.GetDirectoryName(_recordsPath)!);
            await using var stream = File.Create(_recordsPath);
            await JsonSerializer.SerializeAsync(stream, records, _json, cancellationToken);
        }
        finally { _gate.Release(); }
    }
}
