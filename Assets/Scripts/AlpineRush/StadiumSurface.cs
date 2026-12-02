using System.Collections.Generic;
using UnityEngine;

namespace AlpineRush
{
    /// <summary>
    /// Visible asphalt, kerbs, lane lines and runoff. No colliders: the driving
    /// surface stays the continuous road mesh.
    /// </summary>
    public static class StadiumSurface
    {
        public static void Build(TrackData track, Transform root)
        {
            if (track == null || track.Samples == null || track.Samples.Length < 4) return;
            var samples = track.Samples;
            float half = track.HalfWidth;
            const float kerb = 1.45f;
            const float lift = 0.012f;
            float inner = half - kerb;

            var asphalt = new Ribbon();
            var kerbs = new Ribbon();
            var paint = new Ribbon();
            var shoulder = new Ribbon();

            for (int i = 0; i < samples.Length; i++)
            {
                int j = (i + 1) % samples.Length;
                var a = samples[i];
                var b = samples[j];
                float distB = b.Distance > a.Distance ? b.Distance : a.Distance + Vector3.Distance(a.Position, b.Position);
                Vector3 upA = Up(a) * lift;
                Vector3 upB = Up(b) * lift;

                asphalt.Quad(
                    a.Position - a.Right * inner + upA,
                    a.Position + a.Right * inner + upA,
                    b.Position + b.Right * inner + upB,
                    b.Position - b.Right * inner + upB,
                    a.Distance * 0.09f, distB * 0.09f);

                kerbs.Quad(
                    a.Position - a.Right * half + upA,
                    a.Position - a.Right * inner + upA,
                    b.Position - b.Right * inner + upB,
                    b.Position - b.Right * half + upB,
                    a.Distance * 0.5f, distB * 0.5f);
                kerbs.Quad(
                    a.Position + a.Right * inner + upA,
                    a.Position + a.Right * half + upA,
                    b.Position + b.Right * half + upB,
                    b.Position + b.Right * inner + upB,
                    a.Distance * 0.5f, distB * 0.5f);

                float edge = inner - 0.38f;
                paint.Quad(Edge(a, -edge, 0.18f, upA), Edge(a, -edge + 0.18f, 0.18f, upA), Edge(b, -edge + 0.18f, 0.18f, upB), Edge(b, -edge, 0.18f, upB), 0f, 1f);
                paint.Quad(Edge(a, edge - 0.18f, 0.18f, upA), Edge(a, edge, 0.18f, upA), Edge(b, edge, 0.18f, upB), Edge(b, edge - 0.18f, 0.18f, upB), 0f, 1f);

                if (((int)(a.Distance / 8f)) % 2 == 0)
                {
                    paint.Quad(
                        a.Position - a.Right * 0.16f + upA + Up(a) * 0.004f,
                        a.Position + a.Right * 0.16f + upA + Up(a) * 0.004f,
                        b.Position + b.Right * 0.16f + upB + Up(b) * 0.004f,
                        b.Position - b.Right * 0.16f + upB + Up(b) * 0.004f,
                        0f, 1f);
                }

                Vector3 dropA = upA - Up(a) * 0.1f;
                Vector3 dropB = upB - Up(b) * 0.1f;
                shoulder.Quad(
                    a.Position - a.Right * (half + 7f) + dropA,
                    a.Position - a.Right * half + dropA,
                    b.Position - b.Right * half + dropB,
                    b.Position - b.Right * (half + 7f) + dropB,
                    a.Distance * 0.06f, distB * 0.06f);
                shoulder.Quad(
                    a.Position + a.Right * half + dropA,
                    a.Position + a.Right * (half + 7f) + dropA,
                    b.Position + b.Right * (half + 7f) + dropB,
                    b.Position + b.Right * half + dropB,
                    a.Distance * 0.06f, distB * 0.06f);
            }

            var roadMat = StyleKit.Lit(new Color(0.22f, 0.22f, 0.24f), 0.42f, 0.02f, StyleKit.AsphaltTex());
            var kerbMat = StyleKit.Lit(Color.white, 0.28f, 0f, StyleKit.KerbTex());
            var paintMat = StyleKit.Lit(new Color(0.95f, 0.95f, 0.96f), 0.15f, 0f);
            var shoulderMat = StyleKit.Lit(new Color(0.62f, 0.63f, 0.64f), 0.12f, 0f, StyleKit.ConcreteTex());
            Make("Asphalt", root, asphalt, roadMat);
            Make("Kerbs", root, kerbs, kerbMat);
            Make("LanePaint", root, paint, paintMat);
            Make("Shoulder", root, shoulder, shoulderMat);
        }

        public static void LayGround(TrackData track, Transform root)
        {
            if (track == null || track.Samples == null || track.Samples.Length == 0) return;
            Bounds bounds = new Bounds(track.Samples[0].Position, Vector3.zero);
            float minY = track.Samples[0].Position.y;
            for (int i = 0; i < track.Samples.Length; i++)
            {
                bounds.Encapsulate(track.Samples[i].Position);
                if (track.Samples[i].Position.y < minY) minY = track.Samples[i].Position.y;
            }

            float groundY = minY - 0.5f;
            float span = Mathf.Max(bounds.size.x, bounds.size.z) + 520f;
            var grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
            grass.name = "Grass";
            if (Application.isPlaying) Object.Destroy(grass.GetComponent<Collider>());
            else Object.DestroyImmediate(grass.GetComponent<Collider>());
            grass.transform.SetParent(root, false);
            grass.transform.position = new Vector3(bounds.center.x, groundY, bounds.center.z);
            grass.transform.localScale = new Vector3(span / 10f, 1f, span / 10f);
            var grassMat = StyleKit.Lit(new Color(0.45f, 0.62f, 0.32f), 0.04f, 0f, StyleKit.GrassTex());
            grassMat.SetTextureScale("_BaseMap", new Vector2(span / 14f, span / 14f));
            var grassRenderer = grass.GetComponent<Renderer>();
            grassRenderer.sharedMaterial = grassMat;
            grassRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            grassRenderer.receiveShadows = true;

            float inset = track.HalfWidth + 22f;
            float width = bounds.size.x - inset * 2f;
            float depth = bounds.size.z - inset * 2f;
            if (width < 30f || depth < 30f) return;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pad.name = "Infield";
            if (Application.isPlaying) Object.Destroy(pad.GetComponent<Collider>());
            else Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(root, false);
            pad.transform.position = new Vector3(bounds.center.x, groundY + 0.03f, bounds.center.z);
            pad.transform.localScale = new Vector3(width / 10f, 1f, depth / 10f);
            var padMat = StyleKit.Lit(new Color(0.55f, 0.56f, 0.58f), 0.1f, 0f, StyleKit.ConcreteTex());
            padMat.SetTextureScale("_BaseMap", new Vector2(width / 12f, depth / 12f));
            var padRenderer = pad.GetComponent<Renderer>();
            padRenderer.sharedMaterial = padMat;
            padRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            padRenderer.receiveShadows = true;
        }

        static Vector3 Up(TrackSample sample)
        {
            return sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
        }

        static Vector3 Edge(TrackSample sample, float lateral, float extra, Vector3 lift)
        {
            return sample.Position + sample.Right * lateral + lift + Up(sample) * extra * 0f;
        }

        static void Make(string name, Transform root, Ribbon ribbon, Material material)
        {
            var mesh = ribbon.ToMesh(name);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        sealed class Ribbon
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float u1)
            {
                int i = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                verts.Add(d);
                uvs.Add(new Vector2(u0, 0f));
                uvs.Add(new Vector2(u0, 1f));
                uvs.Add(new Vector2(u1, 1f));
                uvs.Add(new Vector2(u1, 0f));
                tris.Add(i);
                tris.Add(i + 3);
                tris.Add(i + 2);
                tris.Add(i);
                tris.Add(i + 2);
                tris.Add(i + 1);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
