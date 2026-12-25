using System;
using System.IO;
using System.Text;
using Game.Core.Consent;
using Game.Store;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The Google Play build (Gate A): an Android App Bundle (32- and 64-bit ARM, native debug symbols inside) signed
    /// with the owner's upload key, Addressables built
    /// into asset packs (Play Asset Delivery), no performance lab, no MCP plugin, version code above the old game's
    /// 99 and one higher on every build. The signing key comes from the owner's Windows user environment variables,
    /// never from the repository: FOTJ_KEYSTORE (path) and FOTJ_KEYSTORE_PASS (optional: FOTJ_KEY_ALIAS, FOTJ_KEY_PASS when
    /// they differ from the defaults). Keystore
    /// settings are put back after the build. Writes Temp/store_build_result.txt.
    /// </summary>
    public static class StoreBuild
    {
        const string ResultPath = "Temp/store_build_result.txt";
        const int FirstVersionCode = 100;   // the old game shipped 99
        /// <summary>The upload key in the owner's keystore (not a secret; FOTJ_KEY_ALIAS overrides it).</summary>
        const string DefaultAlias = "metaphasegames";

        [MenuItem("Game/Build/Google Play Bundle (AAB)")]
        public static void BuildMenu() => Debug.Log("[build] " + Build());

        /// <summary>
        /// The same upload with the GAME_PLAYTEST define: the Gate B question card shows after each hunt. For the
        /// internal test track only, never for a public release.
        /// </summary>
        [MenuItem("Game/Build/Google Play Bundle (AAB, playtest)")]
        public static void BuildPlaytestMenu() => Debug.Log("[build] " + Build(playtest: true));

        public const string PlaytestDefine = "GAME_PLAYTEST";

        /// <summary>
        /// The same bundle signed with the debug key, version code unchanged, for testing asset packs on a phone over
        /// USB (bundletool --local-testing) before anything goes to Play.
        /// </summary>
        [MenuItem("Game/Build/Local Test Bundle (AAB, debug key)")]
        public static void BuildLocalTestMenu() => Debug.Log("[build] " + Build(forUpload: false));

        static string Env(string name) =>
            Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User) ?? Environment.GetEnvironmentVariable(name);

        public static string Build(bool forUpload = true, bool playtest = false)
        {
            var text = new StringBuilder();
            if (!forUpload) return BuildBundle(null, null, null, null, playtest, text);
            string keystore = Env("FOTJ_KEYSTORE"), storePass = Env("FOTJ_KEYSTORE_PASS");
            string alias = Env("FOTJ_KEY_ALIAS") ?? DefaultAlias, keyPass = Env("FOTJ_KEY_PASS") ?? storePass;   // the key's password is the keystore's
            if (string.IsNullOrEmpty(keystore) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
                return Finish("result=Failed missing signing variables (FOTJ_KEYSTORE, FOTJ_KEYSTORE_PASS)");
            if (!File.Exists(keystore)) return Finish("result=Failed keystore file not found at FOTJ_KEYSTORE");
            return BuildBundle(keystore, storePass, alias, keyPass, playtest, text);
        }

        static string BuildBundle(string keystore, string storePass, string alias, string keyPass, bool playtest, StringBuilder text)
        {
            bool forUpload = keystore != null;

            bool keepCustom = PlayerSettings.Android.useCustomKeystore;
            string keepName = PlayerSettings.Android.keystoreName, keepAlias = PlayerSettings.Android.keyaliasName;
            bool keepBundle = EditorUserBuildSettings.buildAppBundle, keepSplit = PlayerSettings.Android.splitApplicationBinary;
            var keepArchs = PlayerSettings.Android.targetArchitectures;
            object keepSymbols = SymbolLevel, keepFormat = SymbolSetting("format");
            int keepCode = PlayerSettings.Android.bundleVersionCode;
            int code = forUpload ? Math.Max(keepCode + 1, FirstVersionCode) : Math.Max(keepCode, FirstVersionCode);
            bool succeeded = false;
            try
            {
                PlayerSettings.Android.useCustomKeystore = forUpload;
                if (forUpload)
                {
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = storePass;
                    PlayerSettings.Android.keyaliasName = alias;
                    PlayerSettings.Android.keyaliasPass = keyPass;
                }
                EditorUserBuildSettings.buildAppBundle = true;
                PlayerSettings.Android.splitApplicationBinary = true;   // asset packs need it
                // 32-bit ARM too: the arm64-only build reached 11,344 fewer devices than the old game (which shipped
                // both). Play delivers each phone only its own code, so the download does not grow. Test builds stay
                // arm64-only, which builds twice as fast.
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
                // native debug symbols (symbol table) inside the bundle: Play shows readable native crashes and ANRs
                // and stops warning about missing symbols
                SymbolLevel = "SymbolTable";
                SetSymbolSetting("format", 1 | 2);   // Zip (kept for the Crashlytics upload) + IncludeInBundle (for Play)
                PlayerSettings.Android.bundleVersionCode = code;
                text.AppendLine(ContentDeliverySetup.SetUp().Trim());
                var privacy = Resources.Load<PrivacyConfig>(PrivacyConfig.ResourceName);
                if (forUpload && (!privacy || !PrivacyConfig.IsWebAddress(privacy.policyUrl)))
                    text.AppendLine("WARNING no privacy policy address in " + PrivacyConfig.ResourceName + ".asset: Google Play wants the policy linked inside the app");

                var store = Resources.Load<StoreConfig>(StoreConfig.ResourceName);
                if (forUpload && (!store || !PlayReceipt.TryKey(store.googlePlayKey, out _)))
                    text.AppendLine("WARNING no usable Google Play licence key in " + StoreConfig.ResourceName + ".asset: receipts are not checked, so made-up purchases are paid out");

                text.Append(AdsBuild.Problems());
                text.Append(CloudBuild.Problems());

                string output = forUpload ? $"Builds/Android/FarmerOfTheJungle-{code}.aab" : "Builds/Android/FarmerOfTheJungle-localtest.aab";
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                McpBuildExclusion.BuildingWithDefine = true;
                using var quiet = new EngineDiagnosticsOff();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = GameScenes.Paths,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                    extraScriptingDefines = playtest ? McpBuildExclusion.BuildDefines(PlaytestDefine) : McpBuildExclusion.BuildDefines(),
                });
                var s = report.summary;
                succeeded = s.result == BuildResult.Succeeded;
                text.AppendLine($"archs={PlayerSettings.Android.targetArchitectures} symbols={SymbolLevel} format={SymbolSetting("format")} versionName={PlayerSettings.bundleVersion}");
                text.AppendLine($"result={s.result} playtest={playtest} versionCode={code} seconds={s.totalTime.TotalSeconds:0} path={output} sizeMB={(File.Exists(output) ? new FileInfo(output).Length / 1048576f : 0f):0.0} errors={s.totalErrors} warnings={s.totalWarnings}");
                foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) text.AppendLine("ERR " + m.content);
            }
            catch (Exception e) { text.AppendLine("result=Failed exception " + e.Message); }
            finally
            {
                McpBuildExclusion.BuildingWithDefine = false;
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.useCustomKeystore = keepCustom;
                PlayerSettings.Android.keystoreName = keepName;
                PlayerSettings.Android.keyaliasName = keepAlias;
                EditorUserBuildSettings.buildAppBundle = keepBundle;
                PlayerSettings.Android.splitApplicationBinary = keepSplit;
                PlayerSettings.Android.targetArchitectures = keepArchs;
                SymbolLevel = keepSymbols;
                if (keepFormat != null) SetSymbolSetting("format", Convert.ToInt32(keepFormat));
                if (!succeeded || !forUpload) PlayerSettings.Android.bundleVersionCode = keepCode;   // only uploads use up version codes
                // Unity wrote the settings to disk when the build started: save the restored ones (the passwords never are)
                EditorUtility.SetDirty(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
                AssetDatabase.SaveAssets();
            }
            return Finish(text.ToString());
        }

        // UnityEditor.Android.UserBuildSettings.DebugSymbols.level, through reflection: its enum lives in an assembly
        // (Unity.Android.Types) that the editor scripts do not reference. Set with the enum value's name.
        static System.Reflection.PropertyInfo SymbolLevelProperty =>
            Type.GetType("UnityEditor.Android.UserBuildSettings, UnityEditor.Android.Extensions")?.GetNestedType("DebugSymbols")?
                .GetProperty("level", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);

        static object SymbolLevel
        {
            get => SymbolLevelProperty?.GetValue(null);
            set
            {
                var p = SymbolLevelProperty;
                if (p == null || value == null) return;
                p.SetValue(null, value is string name ? Enum.Parse(p.PropertyType, name) : value);
            }
        }

        static object SymbolSetting(string name) =>
            Type.GetType("UnityEditor.Android.UserBuildSettings, UnityEditor.Android.Extensions")?.GetNestedType("DebugSymbols")?
                .GetProperty(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.GetValue(null);

        static void SetSymbolSetting(string name, int value)
        {
            var p = Type.GetType("UnityEditor.Android.UserBuildSettings, UnityEditor.Android.Extensions")?.GetNestedType("DebugSymbols")?
                .GetProperty(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
            if (p != null) p.SetValue(null, Enum.ToObject(p.PropertyType, value));
        }

        static string Finish(string text)
        {
            File.WriteAllText(ResultPath, text);
            return text;
        }
    }
}
