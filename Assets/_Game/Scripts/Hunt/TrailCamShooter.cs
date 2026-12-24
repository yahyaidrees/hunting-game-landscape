using System.Collections.Generic;
using System.Linq;
using Game.Core.Audio;
using Game.Economy;
using Game.Save;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Hunt
{
    /// <summary>
    /// Leaves the trail camera at the kill site after a won hunt (M4; owner, 2026-12-15) and takes its night photos
    /// there and then: what will come by is known now (the next story hunt's predator, sometimes tomorrow's daily
    /// prowler), so each photo is rendered in this scene, at night, lit by the camera's infrared flash, turned into a
    /// grainy black-and-white trail camera picture and saved beside the save. The farm shows them hours later.
    /// </summary>
    public sealed class TrailCamShooter : MonoBehaviour
    {
        [Tooltip("The predators that can come by, as hunts name them (\"Wolf\"), each with its prefab.")]
        [SerializeField] string[] species = { "Wolf", "Fox", "Jackal", "WildDog" };
        [SerializeField] GameObject[] prefabs;
        [Tooltip("The strap pulled tight, the buckle, a beep (TL-02).")]
        [SerializeField] SoundCue placedSound;

        [Header("The shot")]
        [Tooltip("How far from the kill site the camera is strapped (m) and how high.")]
        [SerializeField] float distance = 3.6f;
        [SerializeField] float height = 0.8f;
        [Tooltip("Vertical, in degrees: a trail camera's lens is narrow (about 55 degrees across).")]
        [SerializeField] float fieldOfView = 34f;
        [Tooltip("How far from the camera the animal stands (m).")]
        [SerializeField] Vector2 animalDistance = new Vector2(3f, 4.6f);
        [Tooltip("The infrared flash: how bright, and where its light has gone (m): the night is black past it.")]
        [SerializeField] float flash = 1.1f;
        [SerializeField] Vector2 flashReach = new Vector2(2f, 18f);

        public static TrailCamShooter Active { get; private set; }

        void Awake() => Active = this;
        void OnDestroy() { if (Active == this) Active = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        /// <summary>The hunt is won and the camera is not out somewhere else.</summary>
        public bool CanLeave(HuntSession s) => s && s.Won && s.Report.outcome != HuntOutcome.Held && !TrailCam.Placed && prefabs != null && prefabs.Any(p => p);

        /// <summary>Leaves the camera here and takes its photos; false when it cannot.</summary>
        public bool Leave(HuntSession s)
        {
            if (!CanLeave(s)) return false;
            var setup = s.Setup;
            Vector3 spot = setup && setup.killSite ? setup.killSite.transform.position
                         : s.Target ? s.Target.transform.position : s.HunterPosition;

            var c = TrailCam.Config;
            ulong seed = (ulong)SaveGame.Now * 2654435761UL ^ (ulong)SaveGame.Data.createdUtc;
            var visitors = TrailCamRules.Visitors(Mathf.Max(1, c.photos), s.NextStoryPredator(), TomorrowsProwler());
            var times = TrailCamRules.Times(c, seed, visitors.Length);
            var photos = new List<TrailPhoto>();
            Vector3 cam = CameraSpot(spot, seed, out var look);
            using (new Hidden(s))
            using (new FlashNight(Quaternion.LookRotation(look - cam), flash, flashReach))
            {
                for (int i = 0; i < visitors.Length; i++)
                {
                    var jpg = Shoot(cam, look, visitors[i], i, seed + (ulong)i * 7919UL, c.width, c.height);
                    if (jpg == null) continue;
                    string file = TrailCam.NewFileName(i);
                    if (TrailCam.WritePhoto(file, jpg)) photos.Add(new TrailPhoto { file = file, species = visitors[i], minute = times[i] });
                }
            }
            if (photos.Count == 0 || !TrailCam.Leave(s.Hunt.title, s.Hunt.huntId, photos)) return false;
            if (placedSound) AudioService.Play(placedSound, s.HunterPosition);
            return true;
        }

        /// <summary>
        /// A trap and survey hunt's photo (hunt 6): the camera just strapped on at <paramref name="camPos"/> will see
        /// the predator walk past <paramref name="look"/> in the night, so it is rendered now, like the trail camera's
        /// own. Returns the photo's file name, or empty when it could not be made.
        /// </summary>
        /// <param name="heading">The way she walks through the frame (flattened); zero: either way.</param>
        public string SurveyPhoto(HuntSession s, Vector3 camPos, Vector3 look, string who, string huntId, Vector3 heading = default)
        {
            if (!s || prefabs == null || !prefabs.Any(p => p)) return "";
            ulong seed = (ulong)SaveGame.Now * 2654435761UL ^ (ulong)SaveGame.Data.createdUtc;
            var c = TrailCam.Config;
            byte[] jpg;
            look += Vector3.up * 0.35f;
            using (new Hidden(s))
            using (new FlashNight(Quaternion.LookRotation(look - camPos), flash, flashReach))
                jpg = Shoot(camPos, look, who, 0, seed, c.width, c.height, heading);   // pose 0: walking through
            string file = $"survey_{huntId}_{SaveGame.Now}.jpg";
            return jpg != null && TrailCam.WritePhoto(file, jpg) ? file : "";
        }

        static string TomorrowsProwler()
        {
            var c = DailyHunt.Config;
            if (!DailyHunt.Opens || !DailyHuntRules.Plan(c, SaveGame.Data, DailyHuntRules.DayAfter(Daily.Today), out var plan)) return null;
            return c.species[plan.species].name;
        }

        // Strapped to a tree at the edge of the kill site: the first of twelve directions that sees the spot.
        Vector3 CameraSpot(Vector3 spot, ulong seed, out Vector3 look)
        {
            look = spot + Vector3.up * 0.35f;
            float start = seed % 360UL;
            Vector3 first = Vector3.zero;
            for (int k = 0; k < 12; k++)
            {
                float a = (start + k * 30f) * Mathf.Deg2Rad;
                Vector3 p = Ground(spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * distance) + Vector3.up * height;
                if (k == 0) first = p;
                if (!Physics.Linecast(p, look + Vector3.up * 0.3f, ~0, QueryTriggerInteraction.Ignore)) return p;
            }
            return first;
        }

        byte[] Shoot(Vector3 camPos, Vector3 look, string who, int index, ulong seed, int w, int h, Vector3 heading = default)
        {
            var prefab = PrefabFor(who);
            var rig = new GameObject("TrailCamShot");
            GameObject animal = null;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            Texture2D tex = null;
            try
            {
                var rot = Quaternion.LookRotation(look - camPos);
                rig.transform.SetPositionAndRotation(camPos, rot);
                if (prefab) animal = Pose(prefab, camPos, rot, animalDistance, index, seed, heading);

                var cam = rig.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = fieldOfView;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 150f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                var data = rig.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = prev;
                Develop(tex, seed);
                return tex.EncodeToJPG(82);
            }
            finally
            {
                if (animal) DestroyImmediate(animal);
                DestroyImmediate(rig);
                rt.Release();
                Destroy(rt);
                if (tex) Destroy(tex);
            }
        }

        GameObject PrefabFor(string who)
        {
            if (prefabs == null) return null;
            for (int i = 0; i < species.Length && i < prefabs.Length; i++)
                if (prefabs[i] && !string.IsNullOrEmpty(who) && who.IndexOf(species[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return prefabs[i];
            return prefabs.FirstOrDefault(p => p);
        }

        // A copy of the predator with nothing alive in it, standing side-on in the frame in a pose from its own clips:
        // walking through, nose down, looking round.
        static GameObject Pose(GameObject prefab, Vector3 camPos, Quaternion view, Vector2 range, int index, ulong seed, Vector3 heading)
        {
            var holder = new GameObject("TrailCamAnimal");
            holder.SetActive(false);   // nothing in the copy wakes up
            var go = Instantiate(prefab, holder.transform);
            foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(b);
            foreach (var a in go.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) DestroyImmediate(a);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
            foreach (var src in go.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(src);

            var rng = new System.Random((int)(seed & 0x7fffffff));
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            Vector3 right = view * Vector3.right, fwd = view * Vector3.forward;
            right.y = 0f; fwd.y = 0f;
            Vector3 at = Ground(camPos + fwd.normalized * R(range.x, range.y) + right.normalized * R(-0.9f, 0.9f));
            float side = rng.NextDouble() < 0.5 ? 1f : -1f;
            heading.y = 0f;
            if (heading.sqrMagnitude > 0.01f) side = Vector3.Dot(heading, right) >= 0f ? 1f : -1f;   // the way she went
            var face = Quaternion.LookRotation(right.normalized * side) * Quaternion.Euler(0f, R(-35f, 35f), 0f);
            go.transform.SetParent(null, true);
            go.transform.SetPositionAndRotation(at, face);
            DestroyImmediate(holder);

            var animator = go.GetComponentInChildren<Animator>(true);
            var clips = animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.animationClips : new AnimationClip[0];
            string[][] wants = { new[] { "Walk" }, new[] { "Sniff", "Smell", "Eat" }, new[] { "Look", "Alert", "Idle" } };
            var want = wants[index % wants.Length];
            var clip = clips.FirstOrDefault(cl => want.Any(k => cl.name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0))
                       ?? clips.FirstOrDefault(cl => cl.name.IndexOf("Idle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                       ?? clips.FirstOrDefault();
            if (animator) animator.enabled = false;
            go.SetActive(true);
            if (clip) clip.SampleAnimation(animator ? animator.gameObject : go, clip.length * R(0.1f, 0.9f));
            return go;
        }

        // The look of a trail camera at night: black and white, the flash's falloff, a dark edge, grain.
        static void Develop(Texture2D tex, ulong seed)
        {
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            uint s = (uint)(seed | 1UL);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = px[i];
                float l = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
                l = Mathf.Pow(l, 0.85f) * 1.15f;
                float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / h - 0.5f;
                l *= 1f - 1.4f * (dx * dx + dy * dy);   // the flash is brightest in the middle
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                l += ((s & 0xffff) / 65535f - 0.5f) * 0.09f;
                l = Mathf.Clamp01(l);
                byte v = (byte)(l * 255f);
                px[i] = new Color32((byte)(v * 0.97f), v, (byte)(v * 0.95f), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
            if (hits.Length == 0) return p;
            var lowest = hits[0];
            foreach (var h in hits) if (h.point.y < lowest.point.y) lowest = h;
            return lowest.point;
        }

        // The night as a trail camera's infrared flash sees it: the world's night, the flash from the camera lighting
        // what is near, and black past its reach (the fog, black and short; the environment's night fog would take
        // the sky's colour instead). Everything goes back as it was.
        sealed class FlashNight : System.IDisposable
        {
            static readonly int GradeParams = Shader.PropertyToID("_EnvGradeParams");
            readonly EnvTimeOfDay env;
            readonly EnvTimeOfDay.Mode mode;
            readonly bool fog;
            readonly FogMode fogMode;
            readonly Color fogColor, ambSky, ambEquator, ambGround;
            readonly float fogStart, fogEnd;
            readonly UnityEngine.Rendering.AmbientMode ambMode;
            readonly Light sun;
            readonly Quaternion sunRot;
            readonly Color sunColor;
            readonly float sunIntensity;
            readonly Vector4 grade;

            public FlashNight(Quaternion view, float flash, Vector2 reach)
            {
                env = EnvTimeOfDay.Active;
                mode = env ? env.mode : EnvTimeOfDay.Mode.Day;
                fog = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
                fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
                ambMode = RenderSettings.ambientMode;
                ambSky = RenderSettings.ambientSkyColor; ambEquator = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
                if (env) env.SetMode(EnvTimeOfDay.Mode.Night);
                sun = env && env.sun ? env.sun : RenderSettings.sun;
                if (sun) { sunRot = sun.transform.rotation; sunColor = sun.color; sunIntensity = sun.intensity; }
                grade = Shader.GetGlobalVector(GradeParams);

                Shader.SetGlobalVector(GradeParams, new Vector4(grade.x, grade.y, grade.z, 0f));   // night fog: the fog colour
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Color.black;
                RenderSettings.fogStartDistance = reach.x;
                RenderSettings.fogEndDistance = reach.y;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = RenderSettings.ambientSkyColor * 0.35f;
                RenderSettings.ambientEquatorColor = RenderSettings.ambientEquatorColor * 0.35f;
                RenderSettings.ambientGroundColor = RenderSettings.ambientGroundColor * 0.35f;
                if (sun)
                {
                    sun.transform.rotation = view * Quaternion.Euler(8f, 0f, 0f);   // from the camera, a little above
                    sun.color = new Color(0.95f, 0.97f, 1f);
                    sun.intensity = flash;
                }
            }

            public void Dispose()
            {
                if (sun) { sun.transform.rotation = sunRot; sun.color = sunColor; sun.intensity = sunIntensity; }
                Shader.SetGlobalVector(GradeParams, grade);
                RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
                RenderSettings.ambientMode = ambMode;
                RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEquator; RenderSettings.ambientGroundColor = ambGround;
                if (env) { env.SetMode(mode); env.Apply(); }
            }
        }

        // Out of the photos while they are taken: the hunt's own things (its trail and signs, the dead predator, the
        // animal it took), the hunter, every decal (prints, glowing rings). Renderers and decals are switched off, not
        // the objects, so nothing reacts.
        sealed class Hidden : System.IDisposable
        {
            readonly List<Renderer> renderers = new List<Renderer>();
            readonly List<DecalProjector> decals = new List<DecalProjector>();

            public Hidden(HuntSession s)
            {
                var roots = new List<GameObject>();
                if (s.Setup) roots.AddRange(s.Setup.parts.Where(p => p));
                if (s.Setup && s.Setup.rescueAnimal) roots.Add(s.Setup.rescueAnimal.gameObject);
                if (s.Target) roots.Add(s.Target.gameObject);
                var hunter = FindFirstObjectByType<Game.Player.FirstPersonController>();
                if (hunter) roots.Add(hunter.gameObject);
                foreach (var r in roots)
                    foreach (var rend in r.GetComponentsInChildren<Renderer>())
                        if (rend.enabled) { rend.enabled = false; renderers.Add(rend); }
                foreach (var d in FindObjectsByType<DecalProjector>(FindObjectsSortMode.None))
                    if (d.enabled) { d.enabled = false; decals.Add(d); }
            }

            public void Dispose()
            {
                foreach (var r in renderers) if (r) r.enabled = true;
                foreach (var d in decals) if (d) d.enabled = true;
            }
        }
    }
}
