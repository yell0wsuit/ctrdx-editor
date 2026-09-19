using System;
using System.Collections.Generic;
using System.Text.Json;

using CtrDxEditor.Content;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Tests for persisted editor settings JSON metadata.</summary>
    public class EditorSettingsTests
    {
        /// <summary>Verifies NativeAOT-safe JSON metadata is generated for app JSON payloads.</summary>
        [Fact]
        public void AppJsonContextProvidesMetadataForSettingsAndLocalization()
        {
            string json = JsonSerializer.Serialize(
                new EditorSettings { ContentPath = "/aot/content" },
                AppJsonContext.Default.EditorSettings);

            EditorSettings? loaded = JsonSerializer.Deserialize(json, AppJsonContext.Default.EditorSettings);

            Assert.Equal("/aot/content", loaded?.ContentPath);
            Dictionary<string, string>? strings = JsonSerializer.Deserialize(
                """{"Window.Title":"Editor"}""",
                AppJsonContext.Default.DictionaryStringString);

            Assert.Equal("Editor", Assert.IsType<Dictionary<string, string>>(strings)["Window.Title"]);
        }

        /// <summary>The decoration fields (remember flag, rope skin, background) survive a JSON round-trip.</summary>
        [Fact]
        public void RoundTripsDecorationFields()
        {
            EditorSettings settings = new()
            {
                RememberDecoration = true,
                RopeSkin = 2,
                Background = 5,
            };
            string json = JsonSerializer.Serialize(settings, AppJsonContext.Default.EditorSettings);
            EditorSettings back = JsonSerializer.Deserialize(json, AppJsonContext.Default.EditorSettings)!;
            Assert.True(back.RememberDecoration);
            Assert.Equal(2, back.RopeSkin);
            Assert.Equal(5, back.Background);
        }

        /// <summary>Verifies the DX executable path survives a source-generated JSON round trip.</summary>
        [Fact]
        public void DxExecutablePathRoundTripsThroughJsonContext()
        {
            string json = JsonSerializer.Serialize(
                new EditorSettings { DxExecutablePath = "/Applications/CutTheRopeDX.app" },
                AppJsonContext.Default.EditorSettings);

            Assert.Contains("dxExecutablePath", json, StringComparison.Ordinal);

            EditorSettings? loaded = JsonSerializer.Deserialize(json, AppJsonContext.Default.EditorSettings);

            Assert.Equal("/Applications/CutTheRopeDX.app", loaded?.DxExecutablePath);
        }

        /// <summary>A settings file written before Preferences existed loads with today's behavior.</summary>
        [Fact]
        public void OldSettingsJsonLoadsWithBehaviorPreservingDefaults()
        {
            EditorSettings s = JsonSerializer.Deserialize(
                """{"contentPath":"/c","ropeSkin":3}""", AppJsonContext.Default.EditorSettings)!;

            Assert.Equal("/c", s.ContentPath);
            Assert.Equal(3, s.RopeSkin);
            Assert.Equal(AppTheme.Dark, s.Theme);
            Assert.Equal(32, s.GridSize);
            Assert.False(s.SnapToGrid);
            Assert.False(s.SnapRotation);
            Assert.True(s.ShowHitboxes);
            Assert.True(s.ShowForceFields);
            Assert.True(s.ShowMovementPaths);
            Assert.Null(s.TempFolder);
            Assert.True(s.RecoveryEnabled);
            Assert.True(s.CheckForUpdates);
        }

        /// <summary>Theme is stored as a lowercase string and round-trips.</summary>
        [Theory]
        [InlineData(AppTheme.System, "system")]
        [InlineData(AppTheme.Light, "light")]
        [InlineData(AppTheme.Dark, "dark")]
        public void ThemeRoundTripsAsLowercaseString(AppTheme theme, string expected)
        {
            string json = JsonSerializer.Serialize(new EditorSettings { Theme = theme }, AppJsonContext.Default.EditorSettings);

            Assert.Contains($"\"theme\": \"{expected}\"", json, StringComparison.Ordinal);
            Assert.Equal(theme, JsonSerializer.Deserialize(json, AppJsonContext.Default.EditorSettings)!.Theme);
        }

        /// <summary>An unrecognized theme falls back to dark without discarding the rest of the file.</summary>
        [Fact]
        public void UnknownThemeFallsBackToDarkAndKeepsOtherFields()
        {
            EditorSettings s = JsonSerializer.Deserialize(
                """{"theme":"sepia","contentPath":"/keep"}""", AppJsonContext.Default.EditorSettings)!;

            Assert.Equal(AppTheme.Dark, s.Theme);
            Assert.Equal("/keep", s.ContentPath);
        }

        /// <summary>Hand-edited grid sizes outside 1..256 are clamped rather than rejected.</summary>
        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(1, 1)]
        [InlineData(256, 256)]
        [InlineData(999, 256)]
        public void GridSizeIsClamped(int stored, int expected)
        {
            EditorSettings s = JsonSerializer.Deserialize(
                $$"""{"gridSize":{{stored}}}""", AppJsonContext.Default.EditorSettings)!;

            Assert.Equal(expected, s.GridSize);
        }
    }
}
