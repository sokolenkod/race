using System.Collections.Generic;
using UnityEngine;

namespace AlpineRush
{
    /// <summary>
    /// Hand-built stadium circuit. Each module is a Kenney Racing Kit tile, or one
    /// generated piece (wallride, loop) snapped to the same entrance and exit rules.
    /// </summary>
    public static class StadiumTrack
    {
        public const float WorldScale = 1.75f;
        const float NativeHalf = 5f;
        const float CornerRadiusNative = 25f;
        const float RampHeightNative = 5.2f;

        static readonly string[] Signs = { "ALPINE RUSH", "SERRA GP", "STADIUM", "NITRO", "COL PEAK" };

        public static TrackWorld Build()
        {
            PropLibrary.EnsureLoaded();
            var models = LoadModels();
            var root = new GameObject("Stadium");
            var builder = new Builder(root.transform, models);
            Vector3 start = builder.Pos;
            float startYaw = builder.Yaw;

            float north = builder.LayNorth();
            builder.PlaceCorner(false, false);
            float east = builder.LayEast();
            builder.PlaceCorner(false, true);
            builder.PlaceCover(north);
            builder.PlaceCorner(false, false);
            builder.PlaceCover(east);
            builder.PlaceCorner(false, false);

            float yawGap = Mathf.DeltaAngle(startYaw, builder.Yaw);
            float closure = Vector3.Distance(builder.Pos, start);

            builder.PlaceFloor();
            var lights = builder.PlaceStartLights();

            var track = TrackData.Seal(builder.Samples, NativeHalf * WorldScale);
            PlaceCheckpointGates(root.transform, models, track);
            float spawn = track.Project(builder.SpawnPoint, 40f);
            return new TrackWorld
            {
                Track = track,
                Lights = lights,
                SpawnDistance = spawn,
                Closure = closure + Mathf.Abs(yawGap) * 0.05f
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
            public Vector3 SpawnPoint;

            readonly Transform root;
            readonly Dictionary<string, GameObject> models;
            int signIndex;

            public Builder(Transform root, Dictionary<string, GameObject> models)
            {
                this.root = root;
                this.models = models;
            }

            public float LayNorth()
            {
                float d = 0f;
                d += PlaceTile("roadStart", 20f, 0f, false, false);
                Vector3 gridStart = Pos;
                d += PlaceTile("roadStartPositions", 20f, 0f, false, false);
                SpawnPoint = Vector3.Lerp(gridStart, Pos, 0.35f);
                d += PlaceCover(900f);
                d += PlaceArrows(2);
                d += PlaceLoop(12f, 150f);
                return d;
            }

            public float LayEast()
            {
                float d = 0f;
                d += PlaceCover(320f);
                d += PlaceArrows(4);
                d += PlaceJump();
                d += PlaceCover(240f);
                return d;
            }

            public float PlaceCover(float worldLength)
            {
                float before = 0f;
                Vector3 from = Pos;
                float longW = 20f * WorldScale;
                float left = worldLength;
                while (left > longW + 0.75f)
                {
                    before += PlaceTile("roadStraightLong", 20f, 0f, false, false);
                    left -= longW;
                }
                if (left > 1.5f)
                    before += PlaceScaledStraight(left);
                DecorateSpan(from, Pos);
                return before;
            }

            public float PlaceArrows(int count)
            {
                float d = 0f;
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = Pos;
                    d += PlaceTile("roadStraightArrow", 10f, 0f, false, false);
                    var pad = new GameObject("BoostPad");
                    pad.transform.SetParent(root, false);
                    pad.transform.position = Vector3.Lerp(at, Pos, 0.5f) + Vector3.up * 0.8f;
                    pad.transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
                    var box = pad.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(12f, 3f, 10f * WorldScale);
                    pad.AddComponent<NitroPad>();
                    AddChevron(pad.transform);
                }
                return d;
            }

            public float PlaceJump()
            {
                float d = 0f;
                d += PlaceTile("roadRampLong", 20f, RampHeightNative, false, false, true);
                float gap = 18f;
                Pos += Forward() * gap;
                d += gap;
                d += PlaceTile("roadRampLong", 20f, RampHeightNative, false, true);
                return d;
            }

            public void PlaceCorner(bool left, bool wall)
            {
                if (!wall) PlaceCornerMesh(!left);
                AppendBank(left, wall ? 66f : 0f);
            }

            public float PlaceLoop(float radius, float travel)
            {
                Vector3 forward = Forward();
                Vector3 right = Right();
                Vector3 origin = Pos;
                int steps = 28;
                float width = NativeHalf * 2f * WorldScale;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                Vector3 prevL = Vector3.zero;
                Vector3 prevR = Vector3.zero;
                bool has = false;
                for (int i = 0; i <= steps; i++)
                {
                    float theta = (i / (float)steps) * Mathf.PI * 2f;
                    float along = radius * Mathf.Sin(theta) + travel * (theta / (Mathf.PI * 2f));
                    float rise = radius * (1f - Mathf.Cos(theta));
                    Vector3 p = origin + forward * along + Vector3.up * rise;
                    Vector3 tangent = forward * (radius * Mathf.Cos(theta) + travel / (Mathf.PI * 2f)) + Vector3.up * (radius * Mathf.Sin(theta));
                    if (tangent.sqrMagnitude < 0.0001f) tangent = forward;
                    tangent.Normalize();
                    Vector3 normal = (Vector3.up * Mathf.Cos(theta) - forward * Mathf.Sin(theta)).normalized;
                    float edge = Mathf.Clamp01(Mathf.Min(theta, Mathf.PI * 2f - theta) / 0.9f);
                    normal = Vector3.Slerp(Vector3.up, normal, edge).normalized;
                    Vector3 side = Vector3.ProjectOnPlane(right, normal);
                    if (side.sqrMagnitude < 0.001f) side = Vector3.Cross(normal, tangent);
                    side.Normalize();
                    if (i < steps)
                    {
                        AddSample(p, tangent, normal, side, 1f / Mathf.Max(8f, radius), false);
                        AddBox(p, tangent, normal, travel / steps + 3.2f, width);
                    }
                    Vector3 l = p - side * (width * 0.5f);
                    Vector3 r = p + side * (width * 0.5f);
                    if (has)
                    {
                        int o = verts.Count;
                        verts.Add(prevL);
                        verts.Add(prevR);
                        verts.Add(r);
                        verts.Add(l);
                        tris.Add(o);
                        tris.Add(o + 1);
                        tris.Add(o + 2);
                        tris.Add(o);
                        tris.Add(o + 2);
                        tris.Add(o + 3);
                    }
                    prevL = l;
                    prevR = r;
                    has = true;
                }
                SpawnStrip(verts, tris, "Loop");
                Pos = origin + forward * travel;
                return travel;
            }

            public void PlaceFloor()
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                Gone(floor.GetComponent<Collider>());
                floor.name = "StadiumFloor";
                floor.transform.SetParent(root, false);
                floor.transform.position = new Vector3(Pos.x, -30f, Pos.z);
                floor.transform.localScale = new Vector3(80f, 1f, 80f);
                floor.GetComponent<Renderer>().sharedMaterial = StyleKit.Lit(new Color(0.05f, 0.07f, 0.1f), 0.15f, 0f);
            }

            public StartLights PlaceStartLights()
            {
                var go = new GameObject("StartLights");
                go.transform.SetParent(root, false);
                var sampleForward = Forward();
                go.transform.position = SpawnPoint + Vector3.up * (6.2f * WorldScale) - sampleForward * 18f;
                go.transform.rotation = Quaternion.LookRotation(sampleForward, Vector3.up);
                var lights = go.AddComponent<StartLights>();
                lights.Lamps = new Renderer[3];
                for (int i = 0; i < 3; i++)
                {
                    var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Gone(lamp.GetComponent<Collider>());
                    lamp.transform.SetParent(go.transform, false);
                    lamp.transform.localPosition = new Vector3((i - 1) * 1.4f, 0f, 0f);
                    lamp.transform.localScale = Vector3.one * 0.55f;
                    lamp.GetComponent<Renderer>().sharedMaterial = StyleKit.Emissive(new Color(0.15f, 0.05f, 0.05f), 0.2f);
                    lights.Lamps[i] = lamp.GetComponent<Renderer>();
                }
                lights.ShowCount(0, false);
                return lights;
            }

            float PlaceTile(string name, float nativeLength, float nativeHeight, bool mirror, bool descend, bool launch = false)
            {
                var go = Spawn(name, mirror, descend);
                if (go == null)
                {
                    float fallback = nativeLength * WorldScale;
                    Vector3 end = Pos + Forward() * fallback + Vector3.up * (descend ? -nativeHeight : nativeHeight) * WorldScale;
                    AppendLine(Pos, end, 0f, launch);
                    Pos = end;
                    return fallback;
                }

                Vector3 anchor = descend
                    ? new Vector3(-NativeHalf, nativeHeight, nativeLength)
                    : new Vector3(-NativeHalf, 0f, 0f);
                Vector3 exitNative = descend
                    ? new Vector3(-NativeHalf, 0f, 0f)
                    : new Vector3(-NativeHalf, nativeHeight, nativeLength);
                Quaternion rot = Quaternion.Euler(0f, Yaw + (descend ? 180f : 0f), 0f);
                go.transform.rotation = rot;
                go.transform.position = Pos - rot * Vector3.Scale(go.transform.localScale, anchor);
                Vector3 exit = go.transform.position + rot * Vector3.Scale(go.transform.localScale, exitNative);
                AppendLine(Pos, exit, 0f, launch);
                float travelled = Vector3.Distance(new Vector3(Pos.x, 0f, Pos.z), new Vector3(exit.x, 0f, exit.z));
                Pos = exit;
                return Mathf.Max(travelled, nativeLength * WorldScale * 0.5f);
            }

            float PlaceScaledStraight(float worldLength)
            {
                var go = Spawn("roadStraight", false, false);
                float native = 10f;
                if (go == null)
                {
                    Vector3 end = Pos + Forward() * worldLength;
                    AppendLine(Pos, end, 0f, false);
                    Pos = end;
                    return worldLength;
                }
                go.transform.localScale = new Vector3(WorldScale, WorldScale, worldLength / native);
                Quaternion rot = Quaternion.Euler(0f, Yaw, 0f);
                go.transform.rotation = rot;
                Vector3 anchor = new Vector3(-NativeHalf, 0f, 0f);
                go.transform.position = Pos - rot * Vector3.Scale(go.transform.localScale, anchor);
                Vector3 exitNative = new Vector3(-NativeHalf, 0f, native);
                Vector3 exit = go.transform.position + rot * Vector3.Scale(go.transform.localScale, exitNative);
                AppendLine(Pos, exit, 0f, false);
                Pos = exit;
                return worldLength;
            }

            void PlaceCornerMesh(bool mirror)
            {
                var go = Spawn("roadCornerLarger", mirror, false);
                if (go == null) return;
                Quaternion rot = Quaternion.Euler(0f, Yaw, 0f);
                go.transform.rotation = rot;
                Vector3 anchor = new Vector3(-NativeHalf, 0f, 0f);
                go.transform.position = Pos - rot * Vector3.Scale(go.transform.localScale, anchor);
            }

            void AppendBank(bool left, float bank)
            {
                float radius = CornerRadiusNative * WorldScale;
                Vector3 forward = Forward();
                Vector3 right = Right();
                Vector3 center = Pos + (left ? -right : right) * radius;
                Vector3 from = Pos - center;
                float sign = left ? -1f : 1f;
                int steps = 22;
                float width = NativeHalf * 2f * WorldScale;
                float seg = radius * Mathf.Deg2Rad * 90f / steps;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                Vector3 prevL = Vector3.zero;
                Vector3 prevR = Vector3.zero;
                bool mesh = bank > 1f;
                bool has = false;
                for (int i = 0; i < steps; i++)
                {
                    float ang = sign * (i / (float)steps) * 90f;
                    Quaternion spin = Quaternion.Euler(0f, ang, 0f);
                    Vector3 p = center + spin * from;
                    Vector3 tangent = (spin * forward).normalized;
                    Vector3 normal = Vector3.up;
                    if (bank > 1f)
                        normal = (Quaternion.AngleAxis((left ? -1f : 1f) * bank, tangent) * Vector3.up).normalized;
                    Vector3 side = Vector3.Cross(normal, tangent).normalized;
                    AddSample(p, tangent, normal, side, sign / radius, false);
                    AddBox(p + tangent * (seg * 0.5f), tangent, normal, seg + 1.3f, width);
                    if (mesh)
                    {
                        Vector3 l = p - side * (width * 0.5f);
                        Vector3 r = p + side * (width * 0.5f);
                        if (has)
                        {
                            int o = verts.Count;
                            verts.Add(prevL);
                            verts.Add(prevR);
                            verts.Add(r);
                            verts.Add(l);
                            tris.Add(o);
                            tris.Add(o + 1);
                            tris.Add(o + 2);
                            tris.Add(o);
                            tris.Add(o + 2);
                            tris.Add(o + 3);
                        }
                        prevL = l;
                        prevR = r;
                        has = true;
                    }
                }
                if (mesh) SpawnStrip(verts, tris, left ? "WallLeft" : "WallRight");
                Pos = center + Quaternion.Euler(0f, sign * 90f, 0f) * from;
                Yaw = Mathf.Repeat(Yaw + sign * 90f, 360f);
            }

            void AppendLine(Vector3 a, Vector3 b, float curvature, bool launch)
            {
                Vector3 delta = b - a;
                float len = delta.magnitude;
                if (len < 0.2f) return;
                Vector3 tangent = delta / len;
                Vector3 right = Vector3.Cross(Vector3.up, new Vector3(tangent.x, 0f, tangent.z));
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                right.Normalize();
                Vector3 normal = Vector3.Cross(right, tangent).normalized;
                if (normal.y < 0f) normal = -normal;
                int steps = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                float width = NativeHalf * 2f * WorldScale;
                for (int i = 0; i < steps; i++)
                {
                    float u = (i + 0.15f) / steps;
                    Vector3 p = Vector3.Lerp(a, b, u);
                    AddSample(p, tangent, normal, right, curvature, launch && u > 0.78f);
                    AddBox(p, tangent, normal, len / steps + 1.05f, width);
                }
            }

            void AddSample(Vector3 position, Vector3 tangent, Vector3 normal, Vector3 right, float curvature, bool launch)
            {
                Samples.Add(new TrackSample
                {
                    Position = position,
                    Tangent = tangent.normalized,
                    Normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up,
                    Right = right.sqrMagnitude > 0.01f ? right.normalized : Vector3.right,
                    Curvature = curvature,
                    Launch = launch ? 1f : 0f
                });
            }

            void AddBox(Vector3 position, Vector3 tangent, Vector3 normal, float length, float width)
            {
                if (tangent.sqrMagnitude < 0.001f || normal.sqrMagnitude < 0.001f) return;
                var go = new GameObject("RoadCol");
                go.layer = AlpineLayers.Road;
                go.transform.SetParent(root, false);
                const float thick = 2.4f;
                go.transform.SetPositionAndRotation(position - normal.normalized * (thick * 0.5f), Quaternion.LookRotation(tangent.normalized, normal.normalized));
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(width + 0.6f, thick, length);
            }

            GameObject Spawn(string name, bool mirror, bool spin)
            {
                if (!models.TryGetValue(name, out var prefab) || prefab == null)
                {
                    Debug.LogError("Missing Racing Kit model " + name);
                    return null;
                }
                var go = Object.Instantiate(prefab);
                go.name = name;
                go.transform.SetParent(root, false);
                float sx = mirror ? -WorldScale : WorldScale;
                go.transform.localScale = new Vector3(sx, WorldScale, WorldScale);
                PropLibrary.UpgradeMaterials(go, false);
                foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Gone(collider);
                return go;
            }

            void SpawnStrip(List<Vector3> verts, List<int> tris, string name)
            {
                if (verts.Count < 4) return;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.Lit(new Color(0.27f, 0.27f, 0.27f), 0.42f, 0.02f);
            }

            void AddChevron(Transform parent)
            {
                var mat = StyleKit.Emissive(new Color(1f, 0.48f, 0.05f), 3.6f);
                for (int i = 0; i < 3; i++)
                {
                    var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Gone(arrow.GetComponent<Collider>());
                    arrow.transform.SetParent(parent, false);
                    arrow.transform.localPosition = new Vector3(0f, -0.35f, -4f + i * 4f);
                    arrow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                    arrow.transform.localScale = new Vector3(2.2f, 0.12f, 2.2f);
                    arrow.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }

            void DecorateSpan(Vector3 a, Vector3 b)
            {
                Vector3 delta = b - a;
                delta.y = 0f;
                float len = delta.magnitude;
                if (len < 40f) return;
                Vector3 dir = delta / len;
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                int count = Mathf.Max(1, Mathf.FloorToInt(len / 70f));
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = a + dir * ((i + 0.5f) * len / count);
                    p.y = 0f;
                    PlaceProp("grandStand", p + right * (16f * WorldScale), dir);
                    PlaceProp(i % 2 == 0 ? "lightRedDouble" : "lightRed", p - right * (18f * WorldScale), dir);
                    PlaceSign(p + right * (16f * WorldScale) + dir * 8f, dir, Signs[signIndex++ % Signs.Length]);
                    if (i % 3 == 0) PlaceProp("tent", p - right * (14f * WorldScale) + dir * 6f, dir);
                    if (i % 2 == 0) PlaceProp("treeLarge", p + right * (28f * WorldScale), dir);
                    PlaceBarriers(p, dir, right);
                }
            }

            void PlaceBarriers(Vector3 p, Vector3 dir, Vector3 right)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var go = Spawn(s < 0 ? "barrierRed" : "barrierWhite", false, false);
                    if (go == null) continue;
                    go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    go.transform.position = p + right * (s * (NativeHalf * WorldScale + 1.2f));
                }
            }

            void PlaceProp(string name, Vector3 position, Vector3 forward)
            {
                var go = Spawn(name, false, false);
                if (go == null) return;
                go.transform.rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.01f ? forward : Vector3.forward, Vector3.up);
                go.transform.position = position;
            }

            void PlaceSign(Vector3 position, Vector3 forward, string text)
            {
                var board = Spawn("billboard", false, false);
                if (board == null) return;
                board.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
                board.transform.position = position + Vector3.up * 0.2f;
                foreach (var renderer in board.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial = StyleKit.Lit(new Color(0.06f, 0.08f, 0.12f), 0.25f, 0.04f);

                var canvasGo = new GameObject("Ad");
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvasGo.transform.SetParent(board.transform, false);
                canvasGo.transform.localPosition = new Vector3(0f, 4.2f, 0.6f);
                canvasGo.transform.localRotation = Quaternion.identity;
                canvasGo.transform.localScale = Vector3.one * 0.02f;
                canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(420f, 120f);
                var label = UiFactory.CreateText(canvasGo.transform, text, 64, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.2f));
                var labelRect = label.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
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
            models.TryGetValue("flagCheckers", out var flag);
            for (int i = 0; i < track.CheckpointDistances.Length; i++)
            {
                var sample = track.SampleAtDistance(track.CheckpointDistances[i] + 1f);
                var gate = new GameObject("Checkpoint_" + i);
                gate.transform.SetParent(root, false);
                gate.transform.SetPositionAndRotation(sample.Position + Vector3.up * 2f, Quaternion.LookRotation(sample.Tangent, Vector3.up));
                var box = gate.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(track.HalfWidth * 2f + 8f, 8f, 12f);
                var cp = gate.AddComponent<Checkpoint>();
                cp.Index = i;

                if (i == 0 || overhead == null) continue;
                var visual = Object.Instantiate(overhead);
                visual.name = "Gate";
                visual.transform.SetParent(root, false);
                visual.transform.localScale = Vector3.one * WorldScale;
                PropLibrary.UpgradeMaterials(visual, false);
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) Gone(collider);
                Quaternion rot = Quaternion.LookRotation(sample.Tangent, Vector3.up);
                visual.transform.rotation = rot;
                visual.transform.position = sample.Position - rot * Vector3.Scale(visual.transform.localScale, new Vector3(-NativeHalf, 0f, 0f));

                if (flag == null || i % 3 != 0) continue;
                var cloth = Object.Instantiate(flag);
                cloth.transform.SetParent(root, false);
                cloth.transform.localScale = Vector3.one * WorldScale;
                PropLibrary.UpgradeMaterials(cloth, false);
                foreach (var collider in cloth.GetComponentsInChildren<Collider>(true)) Gone(collider);
                cloth.transform.rotation = rot;
                cloth.transform.position = sample.Position + rot * Vector3.right * (track.HalfWidth + 1.5f);
            }
        }
    }
}
