using System.IO;

using CtrDxEditor.Content;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Resolves where recovery and playtest files go from the temp-folder preference.</summary>
    public class TempLocationTests
    {
        private static readonly string Data = Path.Combine("data");
        private static readonly string Custom = Path.Combine("custom");

        /// <summary>No preference keeps today's locations.</summary>
        [Fact]
        public void UnsetUsesDefaults()
        {
            TempLocations t = TempLocation.Resolve(null, Data, _ => true);

            Assert.Equal(Path.Combine(Data, "recovery.json"), t.RecoveryPath);
            Assert.Null(t.RecoveryFallbackPath);
            Assert.Null(t.PlaytestRoot);
            Assert.False(t.ConfiguredUnavailable);
        }

        /// <summary>A usable folder holds both, and recovery falls back to the old default for one launch's pickup.</summary>
        [Fact]
        public void UsableFolderHoldsRecoveryAndPlaytest()
        {
            TempLocations t = TempLocation.Resolve(Custom, Data, _ => true);

            Assert.Equal(Path.Combine(Custom, "recovery.json"), t.RecoveryPath);
            Assert.Equal(Path.Combine(Data, "recovery.json"), t.RecoveryFallbackPath);
            Assert.Equal(Custom, t.PlaytestRoot);
            Assert.Equal(Custom, t.ConfiguredFolder);
            Assert.False(t.ConfiguredUnavailable);
        }

        /// <summary>A missing or unwritable folder falls back to defaults and is flagged.</summary>
        [Fact]
        public void UnusableFolderFallsBackAndFlags()
        {
            TempLocations t = TempLocation.Resolve(Custom, Data, _ => false);

            Assert.Equal(Path.Combine(Data, "recovery.json"), t.RecoveryPath);
            Assert.Null(t.PlaytestRoot);
            Assert.Equal(Custom, t.ConfiguredFolder);
            Assert.True(t.ConfiguredUnavailable);
        }
    }
}
