using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlpineRush.Editor
{
    public static class RoadHoldTest
    {
        public static void Run()
        {
            int code = 0;
            try
            {
                Time.fixedDeltaTime = 0.02f;
                Time.maximumDeltaTime = 0.033f;
                Physics.queriesHitBackfaces = true;
                TrackWorld world = TrackBuilder.Build();
                Physics.SyncTransforms();
                TrackData track = world.Track;
                string docs = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Docs"));
                Directory.CreateDirectory(docs);
                CaptureTrack(track, world.SpawnDistance, docs);
                CaptureUi(world, docs);

                int checks = 0;
                int misses = 0;
                float worstGap = 0f;
                float half = track.HalfWidth - 0.8f;
                for (int i = 0; i < track.Samples.Length; i++)
                {
                    var sample = track.Samples[i];
                    Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                    Vector3 side = sample.Right.sqrMagnitude > 0.25f ? sample.Right.normalized : Vector3.right;
                    Check(sample.Position, normal, ref checks, ref misses, ref worstGap);
                    Check(sample.Position - side * half, normal, ref checks, ref misses, ref worstGap);
                    Check(sample.Position + side * half, normal, ref checks, ref misses, ref worstGap);
                }

                float startDistance = world.SpawnDistance + 4f;
                var raceGo = new GameObject("RoadHoldRace");
                var race = raceGo.AddComponent<RaceManager>();
                var car = new GameObject("RoadHoldCar");
                var racer = car.AddComponent<Racer>();
                var vehicle = car.AddComponent<ArcadeVehicle>();
                racer.Vehicle = vehicle;
                racer.IsPlayer = true;
                racer.RacerName = "Hold";
                racer.NextCheckpoint = 1;
                racer.TrackDistance = startDistance;
                vehicle.IsPlayer = true;
                vehicle.Scripted = true;
                vehicle.ScriptedThrottle = 1f;
                vehicle.EnsureReady();
                race.BeginImmediate(track, racer);
                TrackSupport.PoseOnRoad(track, startDistance, 0f, out Vector3 start, out Quaternion rotation);
                vehicle.Place(start, rotation, 30f);
                racer.TrackDistance = startDistance;

                const float dt = 0.02f;
                int steps = 0;
                int maxSteps = Mathf.CeilToInt(track.Length * 2f / 18f / dt) + 400;
                float lowest = 10f;
                bool dropped = false;
                while (racer.CompletedLaps < 2 && steps < maxSteps)
                {
                    Steer(track, racer, vehicle);
                    float before = racer.TrackDistance;
                    vehicle.Step(dt);
                    float along = track.StableProject(car.transform.position, racer.TrackDistance);
                    racer.TrackDistance = along;
                    Award(racer, track, before, along);
                    var sample = track.SampleAtDistance(along);
                    Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                    float above = Vector3.Dot(car.transform.position - sample.Position, normal);
                    if (above < lowest) lowest = above;
                    if (above < -0.05f || vehicle.RecoveryCount > 0 || car.transform.position.y < -2f)
                    {
                        dropped = true;
                        break;
                    }
                    steps++;
                }

                bool rays = misses == 0 && worstGap < 1f;
                bool drove = racer.CompletedLaps >= 2 && !dropped;
                bool closed = world.Closure < 0.2f;
                if (!rays || !drove || !closed)
                {
                    Debug.LogError("ROAD HOLD FAIL checks=" + checks
                        + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.00")
                        + " lowest=" + lowest.ToString("0.00")
                        + " dropped=" + dropped
                        + " recoveries=" + vehicle.RecoveryCount
                        + " why=" + vehicle.LastRecovery
                        + " laps=" + racer.CompletedLaps
                        + " steps=" + steps
                        + " closure=" + world.Closure.ToString("0.000")
                        + " length=" + track.Length.ToString("0")
                        + " dist=" + racer.TrackDistance.ToString("0")
                        + " y=" + car.transform.position.y.ToString("0.00"));
                    code = 1;
                }
                else
                {
                    Debug.Log("ROAD HOLD OK checks=" + checks
                        + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.000")
                        + " lowest=" + lowest.ToString("0.00")
                        + " closure=" + world.Closure.ToString("0.000")
                        + " length=" + track.Length.ToString("0")
                        + " steps=" + steps
                        + " lapTime=" + (steps * dt / 2f).ToString("0.0"));
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("ROAD HOLD EXCEPTION " + ex);
                code = 1;
            }

            EditorApplication.Exit(code);
        }

        static void Check(Vector3 pos, Vector3 normal, ref int checks, ref int misses, ref float worstGap)
        {
            checks++;
            Vector3 origin = pos + normal * 3f;
            if (!Physics.Raycast(origin, -normal, out RaycastHit hit, 6f, 1 << AlpineLayers.Road, QueryTriggerInteraction.Ignore))
            {
                misses++;
                worstGap = Mathf.Max(worstGap, 99f);
                return;
            }
            float gap = Mathf.Abs(hit.distance - 3f);
            float surface = Mathf.Abs(Vector3.Dot(hit.point - pos, normal));
            gap = Mathf.Max(gap, surface);
            if (gap > worstGap) worstGap = gap;
            if (gap >= 1f || Vector3.Dot(hit.normal, normal) < 0.35f) misses++;
        }

        static void Steer(TrackData track, Racer racer, ArcadeVehicle vehicle)
        {
            var here = track.SampleAtDistance(racer.TrackDistance);
            var ahead = track.SampleAtDistance(racer.TrackDistance + 24f);
            Vector3 local = vehicle.transform.InverseTransformPoint(ahead.Position);
            float lat = Vector3.Dot(vehicle.transform.position - here.Position, here.Right);
            vehicle.ScriptedSteer = Mathf.Clamp(local.x / 6.5f - lat / 4.5f, -1f, 1f);
            vehicle.ScriptedThrottle = 1f;
            vehicle.ScriptedNitro = Mathf.Abs(here.Curvature) < 0.004f;
        }

        static void Award(Racer racer, TrackData track, float before, float after)
        {
            if (racer.Finished || track.CheckpointDistances == null) return;
            int next = racer.NextCheckpoint;
            if (next < 0 || next >= track.CheckpointDistances.Length) return;
            float cp = track.CheckpointDistances[next];
            bool crossed = next == 0
                ? before > track.Length * 0.55f && after < track.Length * 0.2f
                : before <= cp && after >= cp - 0.5f;
            if (crossed) racer.PassCheckpoint(next);
        }

        static void CaptureTrack(TrackData track, float spawn, string docs)
        {
            Bounds bounds = new Bounds(track.Samples[0].Position, Vector3.zero);
            for (int i = 0; i < track.Samples.Length; i++) bounds.Encapsulate(track.Samples[i].Position);
            var top = new GameObject("TopCam").AddComponent<Camera>();
            top.orthographic = true;
            top.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.08f;
            top.transform.position = new Vector3(bounds.center.x, bounds.max.y + 80f, bounds.center.z);
            top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            top.clearFlags = CameraClearFlags.SolidColor;
            top.backgroundColor = new Color(0.45f, 0.62f, 0.82f);
            top.nearClipPlane = 0.3f;
            top.farClipPlane = 800f;
            Shot(top, Path.Combine(docs, "track-top.png"), 1600, 1600);

            var sample = track.SampleAtDistance(spawn + 40f);
            var chase = new GameObject("ChaseCam").AddComponent<Camera>();
            chase.fieldOfView = 55f;
            Vector3 camPos = sample.Position - sample.Tangent * 12f + Vector3.up * 3.2f;
            chase.transform.position = camPos;
            chase.transform.LookAt(sample.Position + sample.Tangent * 40f + Vector3.up * 0.8f);
            chase.clearFlags = CameraClearFlags.SolidColor;
            chase.backgroundColor = new Color(0.55f, 0.72f, 0.9f);
            chase.nearClipPlane = 0.2f;
            chase.farClipPlane = 800f;
            Shot(chase, Path.Combine(docs, "track-chase.png"), 1600, 900);
            Object.DestroyImmediate(top.gameObject);
            Object.DestroyImmediate(chase.gameObject);
        }

        static void CaptureUi(TrackWorld world, string docs)
        {
            var host = new GameObject("MenuPreview");
            var menu = host.AddComponent<MenuBootstrap>();
            menu.BuildUi();
            var menuCanvas = FindCanvas("MenuCanvas");
            ShotCanvas(menuCanvas, Path.Combine(docs, "menu.png"));
            Object.DestroyImmediate(host);
            if (menuCanvas != null) Object.DestroyImmediate(menuCanvas.gameObject);

            var raceGo = new GameObject("HudPreview");
            var race = raceGo.AddComponent<RaceManager>();
            var playerGo = new GameObject("PreviewPlayer");
            var player = playerGo.AddComponent<Racer>();
            player.RacerName = "You";
            player.IsPlayer = true;
            player.BestLap = 72.4f;
            player.FinishTime = 118.2f;
            race.BeginImmediate(world.Track, player);
            player.CompletedLaps = 3;
            player.Finished = true;
            race.SortStandings();
            var hud = raceGo.AddComponent<RaceHud>();
            hud.Build(race);
            hud.Tick();
            if (hud.MinimapImage != null) hud.MinimapImage.color = new Color(0.08f, 0.1f, 0.14f, 1f);
            var hudCanvas = FindCanvas("RaceCanvas");
            ShotCanvas(hudCanvas, Path.Combine(docs, "hud.png"));
            hud.SetPaused(true);
            ShotCanvas(hudCanvas, Path.Combine(docs, "pause.png"));
            hud.SetPaused(false);
            hud.ShowResults();
            ShotCanvas(hudCanvas, Path.Combine(docs, "results.png"));
            Object.DestroyImmediate(raceGo);
            Object.DestroyImmediate(playerGo);
        }

        static Canvas FindCanvas(string name)
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvases[i].name == name) return canvases[i];
            return null;
        }

        static void ShotCanvas(Canvas canvas, string path)
        {
            if (canvas == null) return;
            var camGo = new GameObject("UiShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.04f, 0.07f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.transform.position = new Vector3(0f, 0f, -12f);
            cam.transform.rotation = Quaternion.identity;
            var rect = canvas.GetComponent<RectTransform>();
            canvas.renderMode = RenderMode.WorldSpace;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            canvas.transform.position = new Vector3(0f, 0f, 0f);
            canvas.transform.rotation = Quaternion.identity;
            canvas.transform.localScale = Vector3.one * 0.01f;
            Shot(cam, path, 1920, 1080);
            Object.DestroyImmediate(camGo);
        }

        static void Shot(Camera cam, string path, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
