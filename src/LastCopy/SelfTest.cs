using LastCopy.Models;
using LastCopy.Services;

namespace LastCopy;

internal static class SelfTest
{
    public static int Run()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "LastCopySelfTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            // 1. Embedded logo assets
            using (Icon appIcon = AssetLoader.GetAppIcon())
            using (Icon trayIcon = AssetLoader.GetTrayIcon())
            using (Bitmap iconBmp = AssetLoader.GetLogoIconBitmap(64))
            using (Bitmap bannerBmp = AssetLoader.GetLogoBannerBitmap())
            {
                Assert(appIcon.Width > 0 && appIcon.Height > 0, "app.ico must load with non-zero size.");
                Assert(trayIcon.Width > 0 && trayIcon.Height > 0, "tray icon must load with non-zero size.");
                Assert(iconBmp.Width == 64 && iconBmp.Height == 64, "logo-icon.png resize failed.");
                Assert(bannerBmp.Width > 100 && bannerBmp.Height > 50, "logo.png must load with valid dimensions.");
            }

            // 2. Legacy string-array history.json migration
            string legacyPath = Path.Combine(tempDir, "history.json");
            File.WriteAllText(legacyPath, "[\"AR__BEIN_ONDEMAND\", \"Nouveau Text Document (3)\"]");

            var store = new HistoryStore(tempDir);
            Assert(store.Entries.Count == 2, "Legacy migration should preserve 2 entries.");
            Assert(store.Entries[0].Text == "AR__BEIN_ONDEMAND", "First legacy item mismatch.");
            Assert(store.Entries[1].Text == "Nouveau Text Document (3)", "Second legacy item mismatch.");

            // 3. Deduplication promotes to top
            store.AddOrPromote("Nouveau Text Document (3)");
            Assert(store.Entries.Count == 2, "Duplicate should not increase count.");
            Assert(store.Entries[0].Text == "Nouveau Text Document (3)", "Duplicate should move to index 0.");

            // 4. Pinning & eviction protection
            string pinnedId = store.Entries[1].Id;
            Assert(store.TogglePin(pinnedId), "TogglePin should succeed.");
            Assert(store.Entries[0].Id == pinnedId && store.Entries[0].IsPinned, "Pinned item must sort to top.");

            store.UpdateSettings(new AppSettings
            {
                MaxItems = 5,
                AutoPaste = false,
                HotkeyPreset = "Ctrl+Alt+V",
                StartWithWindows = false
            });

            for (int i = 1; i <= 7; i++)
            {
                store.AddOrPromote($"Item-{i}");
            }

            Assert(store.Entries.Any(e => e.Id == pinnedId), "Pinned item must never be evicted.");
            Assert(store.Entries.Count(e => !e.IsPinned) == 5, "Unpinned items should cap at MaxItems=5.");

            store.ClearUnpinned();
            Assert(store.Entries.Count == 1 && store.Entries[0].Id == pinnedId, "ClearUnpinned must keep pinned items.");

            // 5. Persistence round-trip
            var reloaded = new HistoryStore(tempDir);
            Assert(reloaded.Entries.Count == 1 && reloaded.Entries[0].Id == pinnedId, "History reload mismatch.");
            Assert(reloaded.Settings.MaxItems == 5, "Settings MaxItems mismatch.");
            Assert(!reloaded.Settings.AutoPaste, "Settings AutoPaste mismatch.");
            Assert(reloaded.Settings.HotkeyPreset == "Ctrl+Alt+V", "Settings HotkeyPreset mismatch.");

            Console.WriteLine("LastCopy self-test passed (assets, legacy migration, dedup, pinning, settings).");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Self-test failed: {ex.Message}");
            return 1;
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup errors.
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
