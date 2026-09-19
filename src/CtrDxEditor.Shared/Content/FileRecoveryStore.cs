using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace CtrDxEditor.Content
{
    /// <summary>Recovery store backed by a JSON file on the local filesystem (desktop).</summary>
    /// <remarks>
    /// Writes go to a sibling temp file that is then moved over the real one, so a crash mid-write
    /// leaves the previous snapshot intact rather than a truncated file. An optional fallback path is
    /// read (never written) so a snapshot left behind by a temp-folder change is still offered.
    /// </remarks>
    /// <param name="path">Where snapshots are written.</param>
    /// <param name="fallbackPath">An older location read when <paramref name="path"/> holds nothing; cleared alongside it.</param>
    public sealed class FileRecoveryStore(string path, string? fallbackPath = null) : IRecoveryStore
    {
        /// <inheritdoc />
        public async Task<RecoverySnapshot?> LoadAsync()
        {
            return await LoadFromAsync(path) ?? (fallbackPath is null ? null : await LoadFromAsync(fallbackPath));
        }

        private static async Task<RecoverySnapshot?> LoadFromAsync(string file)
        {
            try
            {
                if (!File.Exists(file))
                {
                    return null;
                }
                string json = await File.ReadAllTextAsync(file);
                return JsonSerializer.Deserialize(json, AppJsonContext.Default.RecoverySnapshot);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <inheritdoc />
        public async Task SaveAsync(RecoverySnapshot snapshot)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                _ = Directory.CreateDirectory(dir);
            }
            string temp = path + ".tmp";
            await File.WriteAllTextAsync(
                temp, JsonSerializer.Serialize(snapshot, AppJsonContext.Default.RecoverySnapshot));
            File.Move(temp, path, overwrite: true);
        }

        /// <inheritdoc />
        public Task ClearAsync()
        {
            TryDelete(path);
            if (fallbackPath is not null)
            {
                TryDelete(fallbackPath);
            }
            return Task.CompletedTask;
        }

        private static void TryDelete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A snapshot that cannot be deleted is offered again next launch; nothing is lost.
            }
        }
    }
}
