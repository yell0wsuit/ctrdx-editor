using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using CtrDxEditor.Content;
using CtrDxEditor.ViewModels;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Preferences apply live and persist through the editor's settings snapshot.</summary>
    public class PreferencesViewModelTests
    {
        private static (PreferencesViewModel Prefs, EditorViewModel Editor, InMemorySettingsStore Store, List<AppTheme> Themes)
            Create(EditorSettings? initial = null, TempLocations? temp = null, Queue<string?>? folderPicks = null)
        {
            InMemorySettingsStore store = new();
            EditorViewModel editor = new(new SpriteCache(new EmptyContentStore()), store, initial ?? new EditorSettings());
            editor.ApplyViewSettings();
            List<AppTheme> applied = [];
            PreferencesViewModel prefs = new(editor, new PreferencesHost
            {
                ApplyTheme = applied.Add,
                TempLocations = temp,
                CanCheckForUpdates = true,
                PickFolder = () => Task.FromResult(folderPicks?.Dequeue()),
            });
            return (prefs, editor, store, applied);
        }

        /// <summary>Choosing a theme applies it at once and saves it.</summary>
        [Fact]
        public async Task ThemeAppliesAndPersists()
        {
            (PreferencesViewModel prefs, EditorViewModel editor, InMemorySettingsStore store, List<AppTheme> themes) = Create();

            prefs.ThemeIndex = 1;
            await editor.PersistSettingsAsync();

            Assert.Equal([AppTheme.Light], themes);
            Assert.Equal(AppTheme.Light, store.Saved!.Theme);
        }

        /// <summary>A valid grid size in the box drives the editor grid.</summary>
        [Fact]
        public void ValidGridTextSetsEditorGrid()
        {
            (PreferencesViewModel prefs, EditorViewModel editor, _, _) = Create();

            prefs.GridSizeText = "8";

            Assert.Equal(8, editor.GridSize);
            Assert.False(prefs.HasGridSizeError);
        }

        /// <summary>Out-of-range or non-numeric text shows an error and leaves the grid alone.</summary>
        [Theory]
        [InlineData("0")]
        [InlineData("257")]
        [InlineData("abc")]
        [InlineData("")]
        public void InvalidGridTextIsRejected(string text)
        {
            (PreferencesViewModel prefs, EditorViewModel editor, _, _) = Create();

            prefs.GridSizeText = text;

            Assert.Equal(32, editor.GridSize);
            Assert.True(prefs.HasGridSizeError);
        }

        /// <summary>Presets set both the grid and the box text.</summary>
        [Fact]
        public void PresetUpdatesGridAndText()
        {
            (PreferencesViewModel prefs, EditorViewModel editor, _, _) = Create();

            prefs.SetGridSizePreset(16);

            Assert.Equal(16, editor.GridSize);
            Assert.Equal("16", prefs.GridSizeText);
        }

        /// <summary>Picking a temp folder saves it and flags that a restart is needed.</summary>
        [Fact]
        public async Task ChangingTempFolderPersistsAndNeedsRestart()
        {
            TempLocations temp = TempLocation.Resolve(null, "data", _ => true);
            (PreferencesViewModel prefs, _, InMemorySettingsStore store, _) = Create(temp: temp, folderPicks: new Queue<string?>(["/picked"]));

            await prefs.ChangeTempFolderCommand.ExecuteAsync(null);

            Assert.Equal("/picked", store.Saved!.TempFolder);
            Assert.True(prefs.RestartRequired);
        }

        /// <summary>A content folder without valid assets is refused with a message.</summary>
        [Fact]
        public async Task InvalidContentFolderIsRejected()
        {
            string empty = Directory.CreateTempSubdirectory("ctrdx-prefs-").FullName;
            try
            {
                TempLocations temp = TempLocation.Resolve(null, "data", _ => true);
                (PreferencesViewModel prefs, EditorViewModel editor, _, _) = Create(temp: temp, folderPicks: new Queue<string?>([empty]));

                await prefs.ChangeContentPathCommand.ExecuteAsync(null);

                Assert.True(prefs.HasContentPathError);
                Assert.Null(editor.CurrentSettingsSnapshot.ContentPath);
                Assert.False(prefs.RestartRequired);
            }
            finally
            {
                Directory.Delete(empty, recursive: true);
            }
        }

        /// <summary>New-level defaults write the same fields the New Level dialog uses.</summary>
        [Fact]
        public async Task DecorationDefaultsPersist()
        {
            (PreferencesViewModel prefs, EditorViewModel editor, InMemorySettingsStore store, _) = Create();

            prefs.RememberDecoration = true;
            prefs.SelectedRopeSkin = prefs.RopeSkinOptions.First(o => o.Id == 3);
            prefs.SelectedBackground = prefs.BackgroundOptions.First(o => o.Id == -1);
            await editor.PersistSettingsAsync();

            Assert.True(store.Saved!.RememberDecoration);
            Assert.Equal(3, store.Saved.RopeSkin);
            Assert.Equal(-1, store.Saved.Background);
        }

        /// <summary>Reset restores the canvas section's defaults.</summary>
        [Fact]
        public void ResetCanvasRestoresDefaults()
        {
            (PreferencesViewModel prefs, EditorViewModel editor, _, _) = Create(new EditorSettings { GridSize = 4, SnapToGrid = true, ShowHitboxes = false });

            prefs.ResetCanvasCommand.Execute(null);

            Assert.Equal(32, editor.GridSize);
            Assert.False(editor.SnapEnabled);
            Assert.True(editor.ShowHitboxes);
            Assert.Equal("32", prefs.GridSizeText);
        }

        /// <summary>The Paths section and update toggle only show where the head supports them.</summary>
        [Fact]
        public void BrowserHidesDesktopOnlySections()
        {
            InMemorySettingsStore store = new();
            EditorViewModel editor = new(new SpriteCache(new EmptyContentStore()), store, new EditorSettings());
            PreferencesViewModel prefs = new(editor, new PreferencesHost { ApplyTheme = _ => { } });

            Assert.False(prefs.ShowPaths);
            Assert.False(prefs.ShowUpdateToggle);
        }
    }
}
