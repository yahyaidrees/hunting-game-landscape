using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Core.Rendering
{
    /// <summary>The mesh of one projector: rebuilt when it moves or changes size, faded with its fade factor.</summary>
    [DisallowMultipleComponent]
    public sealed class GroundDecalMesh : MonoBehaviour
    {
        DecalProjector projector;
        Mesh mesh;
        MeshRenderer meshRenderer;
        MaterialPropertyBlock block;
        Material sourceMaterial;
        Vector3 builtPosition, builtSize, builtPivot;
        Quaternion builtRotation;
        float builtFade = -1f;
        Vector2 builtUVScale, builtUVBias;
        static readonly RaycastHit[] hits = new RaycastHit[8];
        static readonly int FadeId = Shader.PropertyToID("_Fade"), UVId = Shader.PropertyToID("_UVScaleBias");

        void Awake()
        {
            projector = GetComponent<DecalProjector>();
            var child = new GameObject("GroundDecalMesh") { hideFlags = HideFlags.DontSave };
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            mesh = new Mesh { name = "GroundDecal" };
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = child.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            block = new MaterialPropertyBlock();
            SetShown(GroundDecalMeshes.IsActive);
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        internal void SetShown(bool on)
        {
            if (meshRenderer) meshRenderer.enabled = on;
            builtFade = -1f;
        }

        void LateUpdate()
        {
            if (!meshRenderer || !meshRenderer.enabled || !projector) return;
            if (!projector.enabled) { meshRenderer.forceRenderingOff = true; return; }
            meshRenderer.forceRenderingOff = false;

            var t = transform;
            if (projector.material != sourceMaterial)
            {
                sourceMaterial = projector.material;
                meshRenderer.sharedMaterial = GroundDecalMeshes.MaterialFor(sourceMaterial);
            }
            if (t.position != builtPosition || t.rotation != builtRotation || projector.size != builtSize || projector.pivot != builtPivot)
                Build();
            if (projector.fadeFactor != builtFade || projector.uvScale != builtUVScale || projector.uvBias != builtUVBias)
            {
                builtFade = projector.fadeFactor;
                builtUVScale = projector.uvScale;
                builtUVBias = projector.uvBias;
                block.SetFloat(FadeId, builtFade);
                block.SetVector(UVId, new Vector4(builtUVScale.x, builtUVScale.y, builtUVBias.x, builtUVBias.y));
                meshRenderer.SetPropertyBlock(block);
            }
        }

        // A grid over the projector's face, each point dropped along the projection (local +Z) onto the first surface
        // in the box that is not the projector's own object (the wolf's shadow must not land on the wolf).
        void Build()
        {
            var t = transform;
            builtPosition = t.position; builtRotation = t.rotation;
            builtSize = projector.size; builtPivot = projector.pivot;
            float extent = Mathf.Max(builtSize.x, builtSize.y);
            int n = extent > 1.6f ? 7 : 5;
            var verts = new Vector3[n * n];
            var normals = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            Vector3 forward = t.forward;
            Transform root = t.root;
            float depth = Mathf.Max(0.05f, builtSize.z);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f), v = j / (n - 1f);
                Vector3 local = builtPivot + new Vector3((u - 0.5f) * builtSize.x, (v - 0.5f) * builtSize.y, -depth * 0.5f);
                Vector3 origin = t.TransformPoint(Vector3.Scale(local, Inverse(t.lossyScale)));
                Vector3 p = origin + forward * depth * 0.5f, nrm = -forward;
                int count = Physics.RaycastNonAlloc(origin, forward, hits, depth, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int h = 0; h < count; h++)
                {
                    var c = hits[h].collider;
                    if (c.transform.root == root || c is CharacterController || hits[h].distance >= best) continue;
                    best = hits[h].distance; p = hits[h].point; nrm = hits[h].normal;
                }
                int k = j * n + i;
                verts[k] = meshRenderer.transform.InverseTransformPoint(p + nrm * 0.01f);
                normals[k] = meshRenderer.transform.InverseTransformDirection(nrm);
                uvs[k] = new Vector2(u, v);
            }
            var tris = new int[(n - 1) * (n - 1) * 6];
            int q = 0;
            for (int j = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                tris[q++] = a; tris[q++] = c; tris[q++] = b;
                tris[q++] = b; tris[q++] = c; tris[q++] = d;
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        static Vector3 Inverse(Vector3 s) => new Vector3(s.x != 0 ? 1f / s.x : 0f, s.y != 0 ? 1f / s.y : 0f, s.z != 0 ? 1f / s.z : 0f);
    }
}
