using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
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
            // The optional Steam achievement/stat manager must stay disconnected
            // in disposable tests, regardless of whether the desktop client is open.
            var initialize = Map(0x060013A8, "d504751a6a6a442940473899cb7ee3bf906c9243b9cc5daba10ccee3e9ccbcd5", "efl", "asr");
            if (initialize.IsStatic || initialize.ReturnType != typeof(bool) || initialize.GetParameters().Length != 0)
                throw new InvalidOperationException("Unexpected Steam manager initialization signature.");
            HarmonyInstance.Patch(initialize, transpiler: new HarmonyMethod(typeof(Runner).GetMethod(nameof(DisconnectTestSteamManager), BindingFlags.Static | BindingFlags.NonPublic)));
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

        private static IEnumerable<CodeInstruction> DisconnectTestSteamManager(IEnumerable<CodeInstruction> instructions)
        {
            var nativeInit = T("efl").GetMethod("SteamHelper_InitSteam", BindingFlags.Static | BindingFlags.Public);
            if (nativeInit == null || nativeInit.ReturnType != typeof(bool) || nativeInit.GetParameters().Length != 0)
                throw new InvalidOperationException("Unexpected Steam helper signature.");
            var list = instructions.ToList();
            int count = 0;
            foreach (var instruction in list)
            {
                if (instruction.opcode != OpCodes.Call || !Equals(instruction.operand, nativeInit)) continue;
                // Keep the native unavailable-manager path, including retry timing.
                instruction.opcode = OpCodes.Ldc_I4_0;
                instruction.operand = null;
                count++;
            }
            if (count != 1) throw new InvalidOperationException("Unexpected Steam helper read count.");
            return list;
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
            var getService = T("bpo").GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Single(m => m.Name == "GetService" && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 0);
            var manager = getService.MakeGenericMethod(T("akt")).Invoke(null, null);
            if (manager == null) return Error("Wait for the native Steam manager to initialize.");
            var connected = Map(0x0600139E, "e9afb6ece94ca162fd0df855a1aecbebdb7d83f423908eab541db6c987d9b954", "efl", "asq");
            if (manager.GetType() != T("efl") || (bool)connected.Invoke(manager, null))
                throw new InvalidOperationException("Disposable Steam manager is not isolated.");
            return Json(new { ok = true, suite = "save-root", root = expected, steamClientRunning = System.Diagnostics.Process.GetProcessesByName("Steam").Length != 0, steamManagerConnected = false });
        }
    }
}
