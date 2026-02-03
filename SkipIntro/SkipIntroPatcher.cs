using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace SkipIntro
{
    public static class SkipIntroPatcher
    {
        internal static ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("SkipIntro");

        public static IEnumerable<string> TargetDLLs => new[] { "assembly_valheim.dll" };

        public static void Initialize()
        {
            Log.LogInfo("Initializing...");

            // Clean up the RuntimeInitializeOnLoads.json entry from a previous version
            // of this mod that incorrectly tried to skip Unity engine splash screens.
            try
            {
                var jsonPath = Path.Combine(Paths.GameRootPath, "valheim_Data", "RuntimeInitializeOnLoads.json");
                if (File.Exists(jsonPath))
                {
                    var json = File.ReadAllText(jsonPath);
                    if (json.Contains("SplashScreenSkipper"))
                    {
                        var entry = "{\"assemblyName\":\"assembly_valheim\",\"nameSpace\":\"SkipIntro\",\"className\":\"SplashScreenSkipper\",\"methodName\":\"Skip\",\"loadTypes\":3,\"isUnityClass\":false},";
                        json = json.Replace(entry, "");
                        File.WriteAllText(jsonPath, json);
                        Log.LogInfo("Cleaned up stale RuntimeInitializeOnLoads.json entry.");
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogWarning($"Failed to clean up RuntimeInitializeOnLoads.json: {e}");
            }
        }

        public static void Patch(AssemblyDefinition assembly)
        {
            try
            {
                var module = assembly.MainModule;

                // Valheim's startup logos (Coffee Stain, Iron Gate, game logo) are shown by
                // the SceneLoader class. In Awake(), it sets _showLogos = true. We patch
                // that to false so the logos are skipped entirely.
                var sceneLoaderType = module.Types.FirstOrDefault(t => t.Name == "SceneLoader");

                if (sceneLoaderType == null)
                {
                    Log.LogWarning("Could not find SceneLoader type.");
                    return;
                }

                var awakeMethod = sceneLoaderType.Methods.FirstOrDefault(m => m.Name == "Awake");

                if (awakeMethod == null)
                {
                    Log.LogWarning("Could not find SceneLoader.Awake method.");
                    return;
                }

                var showLogosField = sceneLoaderType.Fields.FirstOrDefault(f => f.Name == "_showLogos");

                if (showLogosField == null)
                {
                    Log.LogWarning("Could not find SceneLoader._showLogos field.");
                    return;
                }

                // Find the `stfld _showLogos` instruction in Awake() and change the
                // preceding `ldc.i4.1` (true) to `ldc.i4.0` (false).
                var instructions = awakeMethod.Body.Instructions;
                for (int i = 1; i < instructions.Count; i++)
                {
                    if (instructions[i].OpCode == OpCodes.Stfld &&
                        instructions[i].Operand is FieldReference fieldRef &&
                        fieldRef.Name == "_showLogos" &&
                        instructions[i - 1].OpCode == OpCodes.Ldc_I4_1)
                    {
                        instructions[i - 1].OpCode = OpCodes.Ldc_I4_0;
                        Log.LogInfo("Patched SceneLoader.Awake: _showLogos = false.");
                        return;
                    }
                }

                Log.LogWarning("Could not find _showLogos = true assignment in SceneLoader.Awake.");
            }
            catch (Exception e)
            {
                Log.LogWarning($"Failed to patch SceneLoader: {e}");
            }
        }
    }
}
