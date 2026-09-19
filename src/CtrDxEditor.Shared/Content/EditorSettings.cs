using System;
using System.Text.Json.Serialization;

namespace CtrDxEditor.Content
{
    /// <summary>Persisted editor settings.</summary>
    public sealed class EditorSettings
    {
        /// <summary>User-configured content directory path, if one has been saved.</summary>
        [JsonPropertyName("contentPath")]
        public string? ContentPath { get; set; }

        /// <summary>Path to the Cut the Rope: DX executable used for playtesting, as picked by the user
        /// (on macOS this is the .app bundle itself, resolved to its inner binary at launch time).</summary>
        [JsonPropertyName("dxExecutablePath")]
        public string? DxExecutablePath { get; set; }

        /// <summary>Whether the New Level dialog persists its decoration picks as defaults.</summary>
        [JsonPropertyName("rememberDecoration")]
        public bool RememberDecoration { get; set; }

        /// <summary>Remembered rope skin id: -1 = Random, else 0..8 (0 = default brown).</summary>
        [JsonPropertyName("ropeSkin")]
        public int RopeSkin { get; set; }

        /// <summary>Remembered background id: 0 = Blank, 1..7 = bgr_01..bgr_07, -1 = Random.</summary>
        [JsonPropertyName("background")]
        public int Background { get; set; }

        /// <summary>Remembered candy skin index: 0 = Candy 1 (default), 1..51 = Candy 2..52, -1 = Random.</summary>
        [JsonPropertyName("candySkin")]
        public int CandySkin { get; set; }

        /// <summary>Remembered Om Nom sitting platform: 0 = Platform 1 (default), 1..16 = Platform 2..17, -1 = Random.</summary>
        [JsonPropertyName("omNomSupport")]
        public int OmNomSupport { get; set; }

        /// <summary>Smallest accepted grid size, in level units.</summary>
        public const int MinGridSize = 1;

        /// <summary>Largest accepted grid size, in level units.</summary>
        public const int MaxGridSize = 256;

        /// <summary>Grid size used until the user picks one; matches what new levels write into XML.</summary>
        public const int DefaultGridSize = 32;

        private int _gridSize = DefaultGridSize;

        /// <summary>Stored theme name (<c>system</c>, <c>light</c>, <c>dark</c>); read through <see cref="Theme"/>.</summary>
        [JsonPropertyName("theme")]
        public string? ThemeName { get; set; }

        /// <summary>The theme preference; unknown or missing stored names read as <see cref="AppTheme.Dark"/>.</summary>
        [JsonIgnore]
        public AppTheme Theme
        {
            get => AppThemeNames.Parse(ThemeName);
            set => ThemeName = AppThemeNames.Format(value);
        }

        /// <summary>Editor grid size in level units, for drawing and snapping. Never written to level XML.</summary>
        [JsonPropertyName("gridSize")]
        public int GridSize
        {
            get => _gridSize;
            set => _gridSize = Math.Clamp(value, MinGridSize, MaxGridSize);
        }

        /// <summary>Whether moves and placements snap to the grid.</summary>
        [JsonPropertyName("snapToGrid")]
        public bool SnapToGrid { get; set; }

        /// <summary>Whether rotation-handle drags snap to each object's angle step.</summary>
        [JsonPropertyName("snapRotation")]
        public bool SnapRotation { get; set; }

        /// <summary>Whether hitboxes are drawn.</summary>
        [JsonPropertyName("showHitboxes")]
        public bool ShowHitboxes { get; set; } = true;

        /// <summary>Whether force fields are drawn.</summary>
        [JsonPropertyName("showForceFields")]
        public bool ShowForceFields { get; set; } = true;

        /// <summary>Whether movement paths are drawn.</summary>
        [JsonPropertyName("showMovementPaths")]
        public bool ShowMovementPaths { get; set; } = true;

        /// <summary>Folder for the recovery snapshot and playtest sessions (desktop); null uses the defaults.</summary>
        [JsonPropertyName("tempFolder")]
        public string? TempFolder { get; set; }

        /// <summary>Whether unsaved work is snapshotted for crash recovery.</summary>
        [JsonPropertyName("recoveryEnabled")]
        public bool RecoveryEnabled { get; set; } = true;

        /// <summary>Whether the desktop editor checks GitHub for a newer release at startup.</summary>
        [JsonPropertyName("checkForUpdates")]
        public bool CheckForUpdates { get; set; } = true;
    }
}
