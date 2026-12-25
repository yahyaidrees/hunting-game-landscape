using System.IO;
using System.Linq;
using System.Xml.Linq;
using Game.Cloud;
using UnityEditor.Android;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Google Play Games in a build (Phase 2 plan, M6). Its library would start by itself at every start of the app and look
    /// for the player's account, before the game could ask anyone: that early start is taken out, and the game starts the
    /// library when it may (<see cref="CloudSave"/>). The game's number at Play Games comes from <see cref="CloudConfig"/>.
    /// </summary>
    public sealed class CloudBuild : IPostGenerateGradleAndroidProject
    {
        const string InitProvider = "com.google.android.gms.games.provider.PlayGamesInitProvider";
        const string AppId = "com.google.android.gms.games.APP_ID", NoNewProfile = "com.google.android.gms.games.SUPPRESS_GAME_PROFILE_CREATION";
        const string IdString = "play_games_app_id", ValuesFile = "src/main/res/values/play_games.xml", Manifest = "src/main/AndroidManifest.xml";
        static readonly XNamespace android = "http://schemas.android.com/apk/res/android", tools = "http://schemas.android.com/tools";

        static CloudConfig Config => Resources.Load<CloudConfig>(CloudConfig.ResourceName);

        public int callbackOrder => int.MaxValue - 4;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var config = Config;
            string id = config && config.HasId ? config.playGamesId : null;
            string launcher = Path.Combine(path, "..", "launcher", Manifest);
            // the app's own manifest has the last word over the libraries'
            if (File.Exists(launcher)) Quiet(launcher);
            else Debug.LogError("[cloud] no launcher manifest: Google Play Games would start by itself in this build");
            if (id != null) WriteId(path, id);
            else Debug.LogWarning("[cloud] no Play Games number in " + CloudConfig.ResourceName + ".asset: this build has no cloud save");
        }

        /// <summary>Takes the library's own early start out.</summary>
        public static void Quiet(string manifest)
        {
            var doc = XDocument.Load(manifest);
            var app = doc.Root.Element("application");
            if (app == null) doc.Root.Add(app = new XElement("application"));
            if (doc.Root.GetPrefixOfNamespace(tools) == null) doc.Root.SetAttributeValue(XNamespace.Xmlns + "tools", tools.NamespaceName);
            app.Elements("provider").Where(p => (string)p.Attribute(android + "name") == InitProvider).Remove();
            app.Add(new XElement("provider",
                new XAttribute(android + "name", InitProvider),
                new XAttribute(android + "authorities", "${applicationId}.playgamesinitprovider"),
                new XAttribute(tools + "node", "remove")));
            doc.Save(manifest);
        }

        /// <summary>The game's number, as Google's library reads it: a text among the app's resources. And no window that
        /// offers a new player profile before the player has tapped "Connect".</summary>
        public static void WriteId(string library, string id)
        {
            string values = Path.Combine(library, ValuesFile);
            Directory.CreateDirectory(Path.GetDirectoryName(values));
            new XDocument(new XElement("resources", new XElement("string", new XAttribute("name", IdString), new XAttribute("translatable", "false"), id))).Save(values);

            string manifest = Path.Combine(library, Manifest);
            var doc = XDocument.Load(manifest);
            var app = doc.Root.Element("application");
            if (app == null) doc.Root.Add(app = new XElement("application"));
            foreach (var (name, value) in new[] { (AppId, "@string/" + IdString), (NoNewProfile, "true") })
            {
                app.Elements("meta-data").Where(m => (string)m.Attribute(android + "name") == name).Remove();
                app.Add(new XElement("meta-data", new XAttribute(android + "name", name), new XAttribute(android + "value", value)));
            }
            doc.Save(manifest);
        }

        /// <summary>What would keep a build from storing farms, one line each; empty when nothing would.</summary>
        public static string Problems()
        {
            var config = Config;
            if (!config || string.IsNullOrEmpty(config.playGamesId)) return "WARNING no Play Games number in " + CloudConfig.ResourceName + ".asset: this build has no cloud save\n";
            if (!config.HasId) return "WARNING the Play Games number in " + CloudConfig.ResourceName + ".asset is not a number: this build has no cloud save\n";
            return config.on ? "" : "WARNING the cloud save is switched off in " + CloudConfig.ResourceName + ".asset\n";
        }
    }
}
