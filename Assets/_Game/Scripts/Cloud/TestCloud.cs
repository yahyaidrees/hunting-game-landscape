#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Cloud
{
    /// <summary>
    /// The editor's cloud (menu Game > Cloud): the stand-in service with its server in a file under Library, so that it is
    /// still there at the next Play. Off unless it is switched on, because a stored farm is joined with whatever save the
    /// editor has: starting a test from another hunt would bring the stored progress back.
    /// </summary>
    public static class TestCloud
    {
        [Serializable]
        sealed class Kept
        {
            public StandInCloud.Server server = new StandInCloud.Server();
            public StandInCloud.Phone phone = new StandInCloud.Phone();
        }

        const string FilePath = "Library/TestCloud.json", OnKey = "fotj.test_cloud.on";
        const int AnswerMs = 700;

        static Kept kept;
        /// <summary>The running game's service (null: not in Play, or switched off).</summary>
        public static StandInCloud Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { kept = null; Active = null; }

        /// <summary>From the next Play on, until the editor closes.</summary>
        public static bool On
        {
            get => SessionState.GetBool(OnKey, false);
            set => SessionState.SetBool(OnKey, value);
        }

        public static StandInCloud.Phone Phone => Read().phone;
        public static StandInCloud.Slot Stored => Read().server.Of(Phone.account);

        static Kept Read()
        {
            if (kept != null) return kept;
            if (File.Exists(FilePath)) kept = JsonUtility.FromJson<Kept>(File.ReadAllText(FilePath));
            return kept ??= new Kept();
        }

        public static void Keep() => File.WriteAllText(FilePath, JsonUtility.ToJson(Read(), true));

        public static StandInCloud Create() => Active = new StandInCloud(Read().server, Read().phone, Later);

        // like a real service: the answer comes a moment later
        static async void Later(Action a)
        {
            await Task.Delay(AnswerMs);
            if (!EditorApplication.isPlaying) return;
            a();
            Keep();
        }

        /// <summary>Empties the server and signs the phone out and in again as new.</summary>
        public static void Forget()
        {
            kept = new Kept();
            Keep();
        }

        /// <summary>Another phone of the same player takes the stored farm, plays, and stores it (null: nothing is stored yet).</summary>
        public static SaveData AnotherPhone(Action<SaveData> plays)
        {
            if (CloudText.Read(Stored.text, out var save, out _) != CloudText.Problem.None) return null;
            plays(save);
            string id = CloudText.Id(CloudText.NewRun(), 1);
            SaveJoin.Stamp(save, id);
            Stored.text = CloudText.Write(save, id);
            Stored.version++;
            Keep();
            return save;
        }
    }
}
#endif
