using System;
using UnityEditor;
using UnityEditor.EngineDiagnostics;

namespace Game.Editor
{
    /// <summary>
    /// Keeps Unity's own engine diagnostics (crash and session data from every phone, on by default) out of a player
    /// build. They can only be switched per build, never per player; this game asks the player first
    /// (Game.Core.Consent) and sends its crashes to Crashlytics. Off from here to Dispose, then the project's own
    /// setting is put back.
    /// </summary>
    public sealed class EngineDiagnosticsOff : IDisposable
    {
        readonly bool was = EngineDiagnosticsSettings.enabled;

        public EngineDiagnosticsOff() => EngineDiagnosticsSettings.enabled = false;

        public void Dispose()
        {
            EngineDiagnosticsSettings.enabled = was;
            AssetDatabase.SaveAssets();   // a build writes the project's settings to disk when it starts
        }
    }
}
