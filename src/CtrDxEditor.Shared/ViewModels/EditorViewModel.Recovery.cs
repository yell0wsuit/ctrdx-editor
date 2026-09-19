using System;
using System.Threading.Tasks;

using CtrDxEditor.Content;

namespace CtrDxEditor.ViewModels
{
    // Unsaved-work recovery: when a snapshot is written, cleared, and restored. The timer that calls in
    // lives on MainView; the rules live here so they can be tested without a window.
    public sealed partial class EditorViewModel
    {
        // The XML this document session last wrote to the recovery slot, or null when the slot holds
        // nothing of ours. Guards clearing, so a clean level never wipes work from an earlier session
        // or a level the user discarded.
        private string? _lastRecoveryXml;

        // The most recent capture, which a clear waits out. Without that, a save landing while a snapshot
        // write is still in flight clears first and the write then puts the saved work back in the slot.
        private Task _pendingRecoveryCapture = Task.CompletedTask;

        /// <summary>
        /// The file name a restored level came from, suggested by its first Save As. Null for any level
        /// that was not restored, and after a load, new, close or save.
        /// </summary>
        public string? RecoveredFileName { get; private set; }

        /// <summary>
        /// Writes a snapshot when the open level has unsaved edits that differ from the last snapshot this
        /// session wrote, and clears this session's snapshot once the level is back to its saved state.
        /// </summary>
        /// <param name="fileName">The level's file name for the Save As suggestion, or null when it has none.</param>
        /// <returns>True when a snapshot was written.</returns>
        public Task<bool> TryCaptureRecoveryAsync(string? fileName)
        {
            Task<bool> capture = CaptureRecoveryAsync(fileName);
            _pendingRecoveryCapture = capture;
            return capture;
        }

        private async Task<bool> CaptureRecoveryAsync(string? fileName)
        {
            if (Recovery is null || !CurrentSettingsSnapshot.RecoveryEnabled || ToXml() is not { } xml)
            {
                return false;
            }

            if (xml == SavedBaselineXml)
            {
                if (_lastRecoveryXml is not null)
                {
                    _lastRecoveryXml = null;
                    await Recovery.ClearAsync();
                }
                return false;
            }

            if (xml == _lastRecoveryXml)
            {
                return false;
            }

            await Recovery.SaveAsync(new RecoverySnapshot
            {
                Xml = xml,
                BaselineXml = SavedBaselineXml ?? string.Empty,
                FileName = fileName,
                RopeSkin = ActiveRopeSkin,
                Background = ActiveBackground,
                CandySkin = ActiveCandySkin,
                OmNomSupport = ActiveOmNomSupport,
                SavedAt = DateTimeOffset.Now,
            });
            _lastRecoveryXml = xml;
            return true;
        }

        /// <summary>
        /// Turns unsaved-work capture on or off and persists the choice. Turning it off also clears the
        /// stored snapshot, so a stale one is never offered at a later launch.
        /// </summary>
        /// <param name="enabled">Whether capture should run.</param>
        /// <returns>A task that completes once the choice is saved and, when disabling, the slot is cleared.</returns>
        public async Task SetRecoveryEnabledAsync(bool enabled)
        {
            CurrentSettingsSnapshot.RecoveryEnabled = enabled;
            await PersistSettingsAsync();
            if (enabled || Recovery is not { } store)
            {
                return;
            }

            // A capture already in flight could land after the clear and resurrect the snapshot.
            try
            {
                await _pendingRecoveryCapture;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CtrDx] Pending recovery capture failed while disabling recovery.\n{ex}");
            }
            _lastRecoveryXml = null;
            await store.ClearAsync();
        }

        /// <summary>Empties the recovery slot, after a save or when the user discards a recovered level.</summary>
        public async Task ClearRecoveryAsync()
        {
            try
            {
                await _pendingRecoveryCapture;
            }
            catch (Exception)
            {
                // The capture's own caller reports its failure; here it only matters that it has finished.
            }

            _lastRecoveryXml = null;
            if (Recovery is not null)
            {
                await Recovery.ClearAsync();
            }
        }

        /// <summary>
        /// Loads a recovered level: its XML, its pre-crash saved baseline (so it stays modified), its
        /// decoration, and its file name for Save As. Throws on unparseable XML before touching any state.
        /// </summary>
        /// <param name="snapshot">The snapshot to restore.</param>
        public void RestoreSnapshot(RecoverySnapshot snapshot)
        {
            LoadLevelXml(snapshot.Xml);
            SavedBaselineXml = snapshot.BaselineXml;
            ActiveRopeSkin = snapshot.RopeSkin;
            ActiveBackground = snapshot.Background;
            ActiveCandySkin = snapshot.CandySkin;
            ActiveOmNomSupport = snapshot.OmNomSupport;
            RecoveredFileName = snapshot.FileName;
        }

        private void ResetRecoverySession()
        {
            _lastRecoveryXml = null;
            RecoveredFileName = null;
        }
    }
}
