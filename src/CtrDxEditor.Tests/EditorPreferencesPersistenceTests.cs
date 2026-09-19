using System.Threading.Tasks;

using CtrDxEditor.Content;
using CtrDxEditor.ViewModels;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>View and snap toggles, and the grid size, are restored at startup and saved on change.</summary>
    public class EditorPreferencesPersistenceTests
    {
        private static EditorViewModel Editor(InMemorySettingsStore store, EditorSettings initial)
        {
            return new EditorViewModel(new SpriteCache(new EmptyContentStore()), store, initial);
        }

        /// <summary>Startup copies the stored toggles onto the editor without writing them back.</summary>
        [Fact]
        public void ApplyViewSettingsRestoresTogglesWithoutSaving()
        {
            InMemorySettingsStore store = new();
            EditorViewModel vm = Editor(store, new EditorSettings
            {
                GridSize = 8,
                SnapToGrid = true,
                SnapRotation = true,
                ShowHitboxes = false,
                ShowForceFields = false,
                ShowMovementPaths = false,
            });

            vm.ApplyViewSettings();

            Assert.Equal(8, vm.GridSize);
            Assert.True(vm.SnapEnabled);
            Assert.True(vm.RotationSnapEnabled);
            Assert.False(vm.ShowHitboxes);
            Assert.False(vm.ShowForceFields);
            Assert.False(vm.ShowMovementPaths);
            Assert.Equal(0, store.SaveCount);
        }

        /// <summary>Flipping a toggle (as the menu does) updates the snapshot and saves it.</summary>
        [Fact]
        public async Task ToggleChangeIsSaved()
        {
            InMemorySettingsStore store = new();
            EditorViewModel vm = Editor(store, new EditorSettings());
            vm.ApplyViewSettings();

            vm.SnapEnabled = true;
            vm.ShowHitboxes = false;
            await vm.PersistSettingsAsync();

            Assert.True(vm.CurrentSettingsSnapshot.SnapToGrid);
            Assert.True(store.Saved!.SnapToGrid);
            Assert.False(store.Saved.ShowHitboxes);
        }

        /// <summary>Grid size writes through and is clamped to the settings range.</summary>
        [Fact]
        public async Task GridSizeIsSavedAndClamped()
        {
            InMemorySettingsStore store = new();
            EditorViewModel vm = Editor(store, new EditorSettings());
            vm.ApplyViewSettings();

            vm.GridSize = 500;
            await vm.PersistSettingsAsync();

            Assert.Equal(256, vm.GridSize);
            Assert.Equal(256, store.Saved!.GridSize);
        }
    }
}
