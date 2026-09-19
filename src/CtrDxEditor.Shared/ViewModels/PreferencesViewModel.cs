using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using CtrDxEditor.Content;
using CtrDxEditor.Localization;

namespace CtrDxEditor.ViewModels
{
    /// <summary>
    /// Backs Edit ▸ Preferences. Every change applies and persists immediately; the snapshot it edits is
    /// the editor's own, so the menus and this dialog can never disagree.
    /// </summary>
    public sealed partial class PreferencesViewModel : ViewModelBase
    {
        private readonly PreferencesHost _host;

        /// <summary>Creates the view model over <paramref name="editor"/>'s settings.</summary>
        /// <param name="editor">The editor whose settings snapshot is edited.</param>
        /// <param name="host">Platform and UI services.</param>
        public PreferencesViewModel(EditorViewModel editor, PreferencesHost host)
        {
            Editor = editor;
            _host = host;
            GridSizeText = editor.GridSize.ToString(CultureInfo.InvariantCulture);
        }

        private EditorSettings Snapshot => Editor.CurrentSettingsSnapshot;

        /// <summary>The editor whose toggles the Canvas section binds directly.</summary>
        public EditorViewModel Editor { get; }

        /// <summary>Whether the desktop-only Paths section is shown.</summary>
        public bool ShowPaths => _host.TempLocations is not null;

        /// <summary>Whether the update-check toggle is shown.</summary>
        public bool ShowUpdateToggle => _host.CanCheckForUpdates;

        /// <summary>True once a change was made that only takes effect after restarting.</summary>
        [ObservableProperty] public partial bool RestartRequired { get; set; }

        // ---- Appearance ----

        /// <summary>Theme as a combo index: 0 System, 1 Light, 2 Dark.</summary>
        public int ThemeIndex
        {
            get => (int)Snapshot.Theme;
            set
            {
                AppTheme theme = (AppTheme)Math.Clamp(value, 0, 2);
                if (theme == Snapshot.Theme)
                {
                    return;
                }
                Snapshot.Theme = theme;
                _host.ApplyTheme(theme);
                OnPropertyChanged();
                _ = Editor.PersistSettingsAsync();
            }
        }

        [RelayCommand]
        private void ResetAppearance()
        {
            ThemeIndex = (int)AppTheme.Dark;
        }

        // ---- Canvas & grid ----

        /// <summary>The grid size box's text; valid values drive <see cref="EditorViewModel.GridSize"/>.</summary>
        [ObservableProperty] public partial string GridSizeText { get; set; }

        /// <summary>Validation message for <see cref="GridSizeText"/>, empty when valid.</summary>
        [ObservableProperty] public partial string GridSizeError { get; set; } = string.Empty;

        /// <summary>Whether <see cref="GridSizeError"/> is showing.</summary>
        public bool HasGridSizeError => GridSizeError.Length > 0;

        partial void OnGridSizeTextChanged(string value)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int size)
                && size is >= EditorSettings.MinGridSize and <= EditorSettings.MaxGridSize)
            {
                GridSizeError = string.Empty;
                Editor.GridSize = size;
            }
            else
            {
                GridSizeError = Localizer.Format(
                    "Dialog.Preferences.GridSize.Error", EditorSettings.MinGridSize, EditorSettings.MaxGridSize);
            }
        }

        partial void OnGridSizeErrorChanged(string value)
        {
            OnPropertyChanged(nameof(HasGridSizeError));
        }

        /// <summary>Applies a preset grid size (the 8 / 16 / 32 / 64 buttons).</summary>
        /// <param name="size">The grid size to apply.</param>
        [RelayCommand]
        public void SetGridSizePreset(int size)
        {
            GridSizeText = size.ToString(CultureInfo.InvariantCulture);
        }

        [RelayCommand]
        private void ResetCanvas()
        {
            SetGridSizePreset(EditorSettings.DefaultGridSize);
            Editor.SnapEnabled = false;
            Editor.RotationSnapEnabled = false;
            Editor.ShowHitboxes = true;
            Editor.ShowForceFields = true;
            Editor.ShowMovementPaths = true;
        }

        // ---- Recovery & updates ----

        /// <summary>Whether unsaved work is snapshotted; off also clears any stored snapshot.</summary>
        public bool RecoveryEnabled
        {
            get => Snapshot.RecoveryEnabled;
            set
            {
                if (value == Snapshot.RecoveryEnabled)
                {
                    return;
                }
                _ = Editor.SetRecoveryEnabledAsync(value);
                OnPropertyChanged();
            }
        }

        /// <summary>Whether the desktop editor checks for a newer release at startup.</summary>
        public bool CheckForUpdates
        {
            get => Snapshot.CheckForUpdates;
            set
            {
                if (value == Snapshot.CheckForUpdates)
                {
                    return;
                }
                Snapshot.CheckForUpdates = value;
                OnPropertyChanged();
                _ = Editor.PersistSettingsAsync();
            }
        }

        [RelayCommand]
        private void ResetRecovery()
        {
            RecoveryEnabled = true;
            CheckForUpdates = true;
        }

        // ---- Paths (desktop) ----

        /// <summary>The configured temp folder, or a "default" label.</summary>
        public string TempFolderDisplay =>
            Snapshot.TempFolder ?? Localizer.Get("Dialog.Preferences.Paths.DefaultLocation");

        /// <summary>True when the configured temp folder could not be used this session.</summary>
        public bool TempFolderUnavailable =>
            _host.TempLocations is { ConfiguredUnavailable: true }
            && Snapshot.TempFolder == _host.TempLocations.ConfiguredFolder;

        /// <summary>The configured content folder, or a "default" label.</summary>
        public string ContentPathDisplay =>
            Snapshot.ContentPath ?? Localizer.Get("Dialog.Preferences.Paths.DefaultLocation");

        /// <summary>Why the last picked content folder was refused, empty when fine.</summary>
        [ObservableProperty] public partial string ContentPathError { get; set; } = string.Empty;

        /// <summary>Whether <see cref="ContentPathError"/> is showing.</summary>
        public bool HasContentPathError => ContentPathError.Length > 0;

        partial void OnContentPathErrorChanged(string value)
        {
            OnPropertyChanged(nameof(HasContentPathError));
        }

        /// <summary>The Cut the Rope: DX location, or a "not set" label.</summary>
        public string DxPathDisplay =>
            Snapshot.DxExecutablePath ?? Localizer.Get("Dialog.Preferences.Paths.NotSet");

        [RelayCommand]
        private async Task ChangeTempFolder()
        {
            if (_host.PickFolder is not { } pick || await pick() is not { } folder)
            {
                return;
            }
            Snapshot.TempFolder = folder;
            await SavePathChangeAsync(nameof(TempFolderDisplay), nameof(TempFolderUnavailable));
        }

        [RelayCommand]
        private async Task ResetTempFolder()
        {
            if (Snapshot.TempFolder is null)
            {
                return;
            }
            Snapshot.TempFolder = null;
            await SavePathChangeAsync(nameof(TempFolderDisplay), nameof(TempFolderUnavailable));
        }

        [RelayCommand]
        private async Task ChangeContentPath()
        {
            if (_host.PickFolder is not { } pick || await pick() is not { } folder)
            {
                return;
            }
            if (!ContentLocation.IsValid(folder))
            {
                ContentPathError = Localizer.Get("Dialog.Preferences.Paths.ContentInvalid");
                return;
            }
            ContentPathError = string.Empty;
            Snapshot.ContentPath = folder;
            await SavePathChangeAsync(nameof(ContentPathDisplay));
        }

        [RelayCommand]
        private async Task ResetContentPath()
        {
            ContentPathError = string.Empty;
            if (Snapshot.ContentPath is null)
            {
                return;
            }
            Snapshot.ContentPath = null;
            await SavePathChangeAsync(nameof(ContentPathDisplay));
        }

        [RelayCommand]
        private async Task ChangeDxPath()
        {
            // The locate flow persists the pick and notifies the editor itself.
            if (_host.PickDxExecutable is { } pick && await pick() is not null)
            {
                OnPropertyChanged(nameof(DxPathDisplay));
            }
        }

        private async Task SavePathChangeAsync(params string[] changed)
        {
            foreach (string name in changed)
            {
                OnPropertyChanged(name);
            }
            RestartRequired = true;
            await Editor.PersistSettingsAsync();
        }

        // ---- New levels ----

        /// <summary>Rope skin choices (incl. Random), shared with the New Level dialog.</summary>
        public IReadOnlyList<RopeSkinOption> RopeSkinOptions { get; } = LevelSettingsViewModel.BuildRopeSkinOptions();

        /// <summary>Background choices (incl. Random).</summary>
        public IReadOnlyList<BackgroundOption> BackgroundOptions { get; } = LevelSettingsViewModel.BuildBackgroundOptions();

        /// <summary>Candy skin choices (incl. Random).</summary>
        public IReadOnlyList<CandySkinOption> CandySkinOptions { get; } = LevelSettingsViewModel.BuildCandySkinOptions();

        /// <summary>Om Nom platform choices (incl. Random).</summary>
        public IReadOnlyList<OmNomSupportOption> OmNomSupportOptions { get; } = LevelSettingsViewModel.BuildOmNomSupportOptions();

        /// <summary>Whether the New Level dialog keeps its decoration picks as defaults.</summary>
        public bool RememberDecoration
        {
            get => Snapshot.RememberDecoration;
            set => SetDecoration(() => Snapshot.RememberDecoration = value, value == Snapshot.RememberDecoration);
        }

        /// <summary>Default rope skin.</summary>
        public RopeSkinOption SelectedRopeSkin
        {
            get => RopeSkinOptions.FirstOrDefault(o => o.Id == Snapshot.RopeSkin) ?? RopeSkinOptions[0];
            set => SetDecoration(() => Snapshot.RopeSkin = value.Id, value is null || value.Id == Snapshot.RopeSkin);
        }

        /// <summary>Default background.</summary>
        public BackgroundOption SelectedBackground
        {
            get => BackgroundOptions.FirstOrDefault(o => o.Id == Snapshot.Background) ?? BackgroundOptions[0];
            set => SetDecoration(() => Snapshot.Background = value.Id, value is null || value.Id == Snapshot.Background);
        }

        /// <summary>Default candy skin.</summary>
        public CandySkinOption SelectedCandySkin
        {
            get => CandySkinOptions.FirstOrDefault(o => o.Id == Snapshot.CandySkin) ?? CandySkinOptions[0];
            set => SetDecoration(() => Snapshot.CandySkin = value.Id, value is null || value.Id == Snapshot.CandySkin);
        }

        /// <summary>Default Om Nom platform.</summary>
        public OmNomSupportOption SelectedOmNomSupport
        {
            get => OmNomSupportOptions.FirstOrDefault(o => o.Id == Snapshot.OmNomSupport) ?? OmNomSupportOptions[0];
            set => SetDecoration(() => Snapshot.OmNomSupport = value.Id, value is null || value.Id == Snapshot.OmNomSupport);
        }

        // A ComboBox can briefly push null while re-templating; the unchanged check treats that as a no-op.
        private void SetDecoration(Action write, bool unchanged, [CallerMemberName] string? name = null)
        {
            if (unchanged)
            {
                return;
            }
            write();
            OnPropertyChanged(name);
            // With no level open, the empty canvas previews the defaults, as it does at startup.
            if (!Editor.HasDocument)
            {
                Editor.InitializeDecorationFromSettings();
            }
            _ = Editor.PersistSettingsAsync();
        }

        [RelayCommand]
        private void ResetNewLevels()
        {
            RememberDecoration = false;
            SelectedRopeSkin = RopeSkinOptions.First(o => o.Id == 0);
            SelectedBackground = BackgroundOptions.First(o => o.Id == 0);
            SelectedCandySkin = CandySkinOptions.First(o => o.Id == 0);
            SelectedOmNomSupport = OmNomSupportOptions.First(o => o.Id == 0);
        }
    }
}
