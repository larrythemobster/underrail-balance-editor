using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private const string DisposableSession = "UBE_DISPOSABLE_SESSION";
        private static string testGameData;

        private void IsolateGameData(string executable, string session)
        {
            Guid id;
            if (!Guid.TryParseExact(session, "N", out id) || id == Guid.Empty)
                throw new InvalidOperationException("Expected a nonempty disposable session ID.");
            if (System.Diagnostics.Process.GetProcessesByName("Steam").Length != 0)
                throw new InvalidOperationException("Close Steam before running a disposable gameplay test.");
            testGameData = Path.Combine(Path.GetDirectoryName(executable), "BepInEx", "test-game-data", id.ToString("N"));
            for (string path = testGameData; path != null; path = Path.GetDirectoryName(path))
            {
                if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The disposable session path contains a link: " + path);
            }
            Directory.CreateDirectory(testGameData);
            var original = Map(0x06001DD2, "7237fa206f15f841e48b2721ac249a3c26c9d8f6ae50b8bb11c441c5b51b62ac", "d5x", "e");
            if (!original.IsStatic || original.ReturnType != typeof(string) || original.GetParameters().Length != 0)
                throw new InvalidOperationException("Unexpected game data path signature.");
            var hook = typeof(Runner).GetMethod(nameof(GameDataPath), BindingFlags.Static | BindingFlags.NonPublic);
            HarmonyInstance.Patch(original, prefix: new HarmonyMethod(hook));
            if (!string.Equals((string)original.Invoke(null, null), testGameData, StringComparison.Ordinal))
                throw new InvalidOperationException("The game did not use the disposable data path.");
            Log.LogInfo("TEST disposable game data: " + testGameData);
        }

        private static bool GameDataPath(ref string __result)
        {
            __result = testGameData;
            return false;
        }

        private static string SaveRoot()
        {
            if (testGameData == null) return Error("Launch with a disposable gameplay session first.");
            var allSaves = Map(0x06001DC7, "224724c00841e340e7b0559ac4dc721ba0992cdc71897473bc9b0269e5ff039b", "d5x", "k");
            var slot = Map(0x06001DCB, "6b571c153f430a937b5229030da957f373b6a09da6d92f738e98d1fc10b35a97", "d5x", "d");
            var previousSlot = Map(0x06001DCA, "a80183e2050e044fb9a7215f71b4c1fadee64f68cfa6d3e0f1a1b2d8f8e0f7c5", "d5x", "e");
            var expected = Path.Combine(testGameData, "Saves");
            const string probe = "path-check";
            if (!string.Equals((string)allSaves.Invoke(null, null), expected, StringComparison.Ordinal) ||
                !string.Equals((string)slot.Invoke(null, new object[] { probe }), Path.Combine(expected, probe), StringComparison.Ordinal) ||
                !string.Equals((string)previousSlot.Invoke(null, new object[] { probe }), Path.Combine(expected, probe + " (previous)"), StringComparison.Ordinal))
                throw new InvalidOperationException("The native save paths do not stay inside the disposable data path.");
            return Json(new { ok = true, suite = "save-root", root = expected });
        }
    }
}
