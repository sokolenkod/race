using System.Collections.Generic;
using UnityEngine;

namespace AlpineRush
{
    /// <summary>
    /// Closed stadium lap made only of Kenney Racing Kit tiles on an exact grid.
    /// One thick collision mesh is built from the same centreline, so tile seams
    /// cannot open a hole under the car.
    /// </summary>
    public static class StadiumTrack
    {
        public const float WorldScale = 2f;
        const float NativeHalf = 5f;
        const float CornerRadiusNative = 25f;
        const float SurfaceLiftNative = 0.2f;
        const float RampHeightNative = 5.2f;
        const float Slab = 4f;

        static readonly string[] Signs = { "ALPINE RUSH", "SERRA GP", "STADIUM", "NITRO", "COL PEAK" };

        public static float HalfWidth => NativeHalf * WorldScale;
        public static float SurfaceLift => SurfaceLiftNative * WorldScale;

        public static TrackWorld Build()
        {
            PropLibrary.EnsureLoaded();
            var models = LoadModels();
            var root = new GameObject("Stadium");
            var builder = new Builder(root.transform, models);

            builder.Lay();
            builder.BuildCollision();
            builder.PlaceFloor();
            var lights = builder.PlaceStartLights();

            var track = TrackData.Seal(builder.Samples, HalfWidth);
            PlaceCheckpointGates(root.transform, models, track);
            Physics.SyncTransforms();

            return new TrackWorld
            {
                Track = track,
                Lights = lights,
                SpawnDistance = track.Project(builder.SpawnPoint, 30f),
                Closure = builder.Closure
            };
        }

        static void Gone(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        static Dictionary<string, GameObject> LoadModels()
        {
            var map = new Dictionary<string, GameObject>();
            var loaded = Resources.LoadAll<GameObject>("Track");
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] == null) continue;
                map[loaded[i].name] = loaded[i];
            }
            return map;
        }

        sealed class Builder
        {
            public readonly List<TrackSample> Samples = new List<TrackSample>();
            public Vector3 Pos;
            public float Yaw;
            public float Height;
            public Vector3 SpawnPoint;
            public float Closure;

            readonly Transform root;
            readonly Dictionary<string, GameObject> models;
            readonly Vector3 origin;
            readonly float originYaw;
            int sign;

            public Builder(Transform root, Dictionary<string, GameObject> models)
            {
                this.root = root;
                this.models = models;
                origin = Pos;
                originYaw = Yaw;
            }

            public void Lay()
            {
                // North, exact tiles. 40 + 40 + 8*40 + 2*20 + 4*40 = 600.
                PlaceTile("roadStart", 20f);
                Vector3 gridStart = Pos;
                PlaceTile("roadStartPositions", 20f);
                SpawnPoint = Vector3.Lerp(gridStart, Pos, 0.45f) + Vector3.up * SurfaceLift;
                Repeat("roadStraightLong", 20f, 8);
                Repeat("roadStraightArrow", 10f, 2, true);
                Repeat("roadStraightLong", 20f, 4);
                DecorateRun(gridStart, Pos);
                Corner(false);

                // East. 6*40 + 2*20 + 40 + 40 + 4*40 = 440.
                Vector3 eastStart = Pos;
                Repeat("roadStraightLong", 20f, 6);
                Repeat("roadStraightArrow", 10f, 2, true);
                Ramp(false);
                Ramp(true);
                Repeat("roadStraightLong", 20f, 4);
                DecorateRun(eastStart, Pos);
                Corner(false);

                // South matches north: 600 / 40 = 15.
                Vector3 southStart = Pos;
                Repeat("roadStraightLong", 20f, 15);
                DecorateRun(southStart, Pos);
                Corner(false);

                // West matches east: 440 / 40 = 11.
                Vector3 westStart = Pos;
                Repeat("roadStraightLong", 20f, 13);
                DecorateRun(westStart, Pos);
                Corner(false);

                float yawGap = Mathf.Abs(Mathf.DeltaAngle(originYaw, Yaw));
                Closure = Vector3.Distance(Pos, origin) + Mathf.Abs(Height) + yawGap * 0.01f;
            }

            void Repeat(string name, float nativeLength, int count, bool boost = false)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = Surface(Pos);
                    PlaceTile(name, nativeLength);
                    if (!boost) continue;
                    var pad = new GameObject("BoostPad");
                    pad.transform.SetParent(root, false);
                    pad.transform.SetPositionAndRotation((at + Surface(Pos)) * 0.5f + Vector3.up * 0.6f, Quaternion.Euler(0f, Yaw, 0f));
                    var box = pad.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(HalfWidth * 1.6f, 3f, nativeLength * WorldScale * 0.92f);
                    pad.AddComponent<NitroPad>();
                    var mat = StyleKit.Emissive(new Color(1f, 0.46f, 0.05f), 3.2f);
                    for (int c = 0; c < 3; c++)
                    {
                        var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Gone(arrow.GetComponent<Collider>());
                        arrow.transform.SetParent(pad.transform, false);
                        arrow.transform.localPosition = new Vector3(0f, 0.05f, -6f + c * 6f);
                        arrow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                        arrow.transform.localScale = new Vector3(2.4f, 0.08f, 2.4f);
                        arrow.GetComponent<Renderer>().sharedMaterial = mat;
                    }
                }
            }

            void PlaceTile(string name, float nativeLength)
            {
                float world = nativeLength * WorldScale;
                Spawn(name, false, Pos, Yaw, Vector3.one * WorldScale, new Vector3(-NativeHalf, 0f, 0f));
                AppendStraight(world, 0f);
            }

            void Ramp(bool down)
            {
                float world = 20f * WorldScale;
                float rise = (down ? -RampHeightNative : RampHeightNative) * WorldScale;
                Spawn("roadRampLong", false, Pos, Yaw + (down ? 180f : 0f), Vector3.one * WorldScale,
                    down ? new Vector3(-NativeHalf, RampHeightNative, 20f) : new Vector3(-NativeHalf, 0f, 0f));
                AppendStraight(world, rise);
            }

            void Corner(bool left)
            {
                bool mirror = !left;
                Spawn("roadCornerLarger", mirror, Pos, Yaw, new Vector3(mirror ? -WorldScale : WorldScale, WorldScale, WorldScale), new Vector3(-NativeHalf, 0f, 0f));
                AppendArc(left);
            }

            void AppendStraight(float length, float rise)
            {
                Vector3 start = Surface(Pos);
                Vector3 end = Surface(Pos + Forward() * length) + Vector3.up * rise;
                Vector3 delta = end - start;
                float span = delta.magnitude;
                Vector3 tangent = span > 0.001f ? delta / span : Forward();
                Vector3 right = Right();
                Vector3 normal = Vector3.Cross(right, tangent).normalized;
                if (normal.y < 0f) normal = -normal;
                int steps = Mathf.Max(1, Mathf.RoundToInt(span));
                for (int i = 0; i < steps; i++)
                    AddSample(Vector3.Lerp(start, end, i / (float)steps), tangent, right, normal, 0f);
                Pos += Forward() * length;
                Height += rise;
            }

            void AppendArc(bool left)
            {
                float radius = CornerRadiusNative * WorldScale;
                float sign = left ? -1f : 1f;
                Vector3 forward = Forward();
                Vector3 right = Right();
                Vector3 center = Pos + (left ? -right : right) * radius;
                Vector3 from = Pos - center;
                float arc = radius * Mathf.PI * 0.5f;
                int steps = Mathf.Max(8, Mathf.RoundToInt(arc));
                for (int i = 0; i < steps; i++)
                {
                    float ang = sign * (i / (float)steps) * 90f;
                    Quaternion spin = Quaternion.Euler(0f, ang, 0f);
                    Vector3 p = center + spin * from + Vector3.up * (Height + SurfaceLift);
                    Vector3 tangent = (spin * forward).normalized;
                    AddSample(p, tangent, Vector3.Cross(Vector3.up, tangent).normalized, Vector3.up, sign / radius);
                }
                Pos = center + Quaternion.Euler(0f, sign * 90f, 0f) * from;
                Yaw = Mathf.Repeat(Yaw + sign * 90f, 360f);
            }

            void AddSample(Vector3 position, Vector3 tangent, Vector3 right, Vector3 normal, float curvature)
            {
                if (Samples.Count > 0 && (Samples[Samples.Count - 1].Position - position).sqrMagnitude < 0.04f)
                    return;
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                Samples.Add(new TrackSample
                {
                    Position = position,
                    Tangent = tangent.normalized,
                    Right = right.normalized,
                    Normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up,
                    Curvature = curvature
                });
            }

            public void BuildCollision()
            {
                int n = Samples.Count;
                if (n < 4) return;
                float half = HalfWidth;
                var verts = new List<Vector3>(n * 4);
                var tris = new List<int>(n * 24);
                for (int i = 0; i < n; i++)
                {
                    var s = Samples[i];
                    Vector3 side = s.Right * half;
                    verts.Add(s.Position - side);
                    verts.Add(s.Position + side);
                    verts.Add(s.Position - side - Vector3.up * Slab);
                    verts.Add(s.Position + side - Vector3.up * Slab);
                }

                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    int a = i * 4;
                    int b = j * 4;
                    // Top, viewed from above, clockwise.
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                    // Bottom.
                    tris.Add(a + 2); tris.Add(b + 3); tris.Add(b + 2);
                    tris.Add(a + 2); tris.Add(a + 3); tris.Add(b + 3);
                    // Left wall.
                    tris.Add(a); tris.Add(a + 2); tris.Add(b + 2);
                    tris.Add(a); tris.Add(b + 2); tris.Add(b);
                    // Right wall.
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b + 3);
                    tris.Add(a + 1); tris.Add(b + 3); tris.Add(a + 3);
                }

                var mesh = new Mesh { name = "RoadSolid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var go = new GameObject("RoadSolid");
                go.layer = AlpineLayers.Road;
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.enabled = false;
                var collider = go.AddComponent<MeshCollider>();
                collider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation
                    | MeshColliderCookingOptions.EnableMeshCleaning
                    | MeshColliderCookingOptions.UseFastMidphase;
                collider.convex = false;
                Physics.BakeMesh(mesh.GetEntityId(), false, collider.cookingOptions);
                collider.sharedMesh = mesh;
            }

            void DecorateRun(Vector3 from, Vector3 to)
            {
                Vector3 delta = to - from;
                delta.y = 0f;
                float len = delta.magnitude;
                if (len < 30f) return;
                Vector3 dir = delta / len;
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                float step = 80f;
                for (float d = step * 0.5f; d < len - 8f; d += step)
                {
                    Vector3 p = from + dir * d;
                    p.y = 0f;
                    PlaceProp("grandStand", p + right * (HalfWidth + 28f), dir, WorldScale);
                    PlaceProp("lightRed", p - right * (HalfWidth + 28f), dir, WorldScale);
                    PlaceSign(p - right * (HalfWidth + 22f), -right, Signs[sign++ % Signs.Length]);
                    PlaceProp((sign % 2 == 0) ? "barrierRed" : "barrierWhite", p + right * (HalfWidth + 8f), dir, WorldScale);
                    PlaceProp((sign % 2 == 0) ? "barrierWhite" : "barrierRed", p - right * (HalfWidth + 8f), dir, WorldScale);
                }
            }

            void PlaceSign(Vector3 position, Vector3 forward, string text)
            {
                var board = Spawn("billboardLow", false, position, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, Vector3.one * (WorldScale * 0.65f), new Vector3(-5f, 0f, 0f));
                if (board == null) return;
                foreach (var renderer in board.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial = StyleKit.Lit(new Color(0.05f, 0.07f, 0.1f), 0.3f, 0.05f);
                var canvasGo = new GameObject("Ad");
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvasGo.transform.SetParent(board.transform, false);
                canvasGo.transform.localPosition = new Vector3(0f, 2.4f, 0.4f);
                canvasGo.transform.localRotation = Quaternion.identity;
                canvasGo.transform.localScale = Vector3.one * 0.012f;
                canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 120f);
                var label = UiFactory.CreateText(canvasGo.transform, text, 72, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.25f));
                var rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            GameObject Spawn(string name, bool mirror, Vector3 anchorWorld, float yaw, Vector3 scale, Vector3 nativeAnchor)
            {
                if (!models.TryGetValue(name, out var prefab) || prefab == null)
                {
                    Debug.LogError("Missing Racing Kit model " + name);
                    return null;
                }
                var go = Object.Instantiate(prefab);
                go.name = name;
                go.transform.SetParent(root, false);
                Vector3 scl = scale;
                if (mirror) scl.x = -Mathf.Abs(scl.x);
                go.transform.localScale = scl;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                go.transform.rotation = rot;
                go.transform.position = anchorWorld - rot * Vector3.Scale(scl, nativeAnchor) + Vector3.up * Height;
                PropLibrary.UpgradeMaterials(go, false);
                foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Gone(collider);
                return go;
            }

            public void PlaceFloor()
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                Gone(floor.GetComponent<Collider>());
                floor.name = "StadiumFloor";
                floor.transform.SetParent(root, false);
                floor.transform.position = new Vector3(0f, -24f, 0f);
                floor.transform.localScale = new Vector3(120f, 1f, 120f);
                floor.GetComponent<Renderer>().sharedMaterial = StyleKit.Lit(new Color(0.62f, 0.7f, 0.76f), 0.15f, 0f);
            }

            public StartLights PlaceStartLights()
            {
                var go = new GameObject("StartLights");
                go.transform.SetParent(root, false);
                Vector3 forward = Quaternion.Euler(0f, originYaw, 0f) * Vector3.forward;
                go.transform.position = SpawnPoint - forward * 16f + Vector3.up * 7.5f;
                go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
                var lights = go.AddComponent<StartLights>();
                lights.Lamps = new Renderer[3];
                for (int i = 0; i < 3; i++)
                {
                    var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Gone(lamp.GetComponent<Collider>());
                    lamp.transform.SetParent(go.transform, false);
                    lamp.transform.localPosition = new Vector3((i - 1) * 1.6f, 0f, 0f);
                    lamp.transform.localScale = Vector3.one * 0.7f;
                    lamp.GetComponent<Renderer>().sharedMaterial = StyleKit.Emissive(new Color(0.2f, 0.05f, 0.05f), 0.15f);
                    lights.Lamps[i] = lamp.GetComponent<Renderer>();
                }
                lights.ShowCount(0, false);
                return lights;
            }

            GameObject PlaceProp(string name, Vector3 position, Vector3 forward, float scale)
            {
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                return Spawn(name, false, position, yaw, Vector3.one * scale, Vector3.zero);
            }

            Vector3 Surface(Vector3 basePoint)
            {
                return basePoint + Vector3.up * (Height + SurfaceLift);
            }

            Vector3 Forward()
            {
                return Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            }

            Vector3 Right()
            {
                return Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
            }
        }

        static void PlaceCheckpointGates(Transform root, Dictionary<string, GameObject> models, TrackData track)
        {
            models.TryGetValue("overhead", out var overhead);
            for (int i = 0; i < track.CheckpointDistances.Length; i++)
            {
                var sample = track.SampleAtDistance(track.CheckpointDistances[i]);
                var gate = new GameObject("Checkpoint_" + i);
                gate.transform.SetParent(root, false);
                Quaternion rot = Quaternion.LookRotation(sample.Tangent, Vector3.up);
                gate.transform.SetPositionAndRotation(sample.Position + Vector3.up * 3f, rot);
                var box = gate.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(track.HalfWidth * 2f + 4f, 8f, 8f);
                var cp = gate.AddComponent<Checkpoint>();
                cp.Index = i;
                if (i == 0 || overhead == null) continue;

                var visual = Object.Instantiate(overhead);
                visual.name = "Gate";
                visual.transform.SetParent(root, false);
                visual.transform.localScale = Vector3.one * WorldScale;
                PropLibrary.UpgradeMaterials(visual, false);
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) Gone(collider);
                visual.transform.rotation = rot;
                visual.transform.position = sample.Position - rot * Vector3.Scale(visual.transform.localScale, new Vector3(-NativeHalf, 0f, 0f));
            }
        }
    }
}
