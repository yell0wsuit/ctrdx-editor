using System.Text.Json;
using System.Threading.Tasks;

using CtrDxEditor.Content;

namespace CtrDxEditor.Tests
{
    /// <summary>An in-memory settings store that keeps a deep copy of each save, for view-model tests.</summary>
    public sealed class InMemorySettingsStore : ISettingsStore
    {
        /// <summary>A copy of the last saved settings, or null before any save.</summary>
        public EditorSettings? Saved { get; private set; }

        /// <summary>How many times <see cref="SaveAsync"/> ran.</summary>
        public int SaveCount { get; private set; }

        /// <inheritdoc />
        public Task<EditorSettings> LoadAsync()
        {
            return Task.FromResult(Saved is null ? new EditorSettings() : Copy(Saved));
        }

        /// <inheritdoc />
        public Task SaveAsync(EditorSettings settings)
        {
            // Copied through JSON so later mutation of the live snapshot cannot rewrite history.
            Saved = Copy(settings);
            SaveCount++;
            return Task.CompletedTask;
        }

        private static EditorSettings Copy(EditorSettings s)
        {
            return JsonSerializer.Deserialize(
                JsonSerializer.Serialize(s, AppJsonContext.Default.EditorSettings),
                AppJsonContext.Default.EditorSettings)!;
        }
    }
}
