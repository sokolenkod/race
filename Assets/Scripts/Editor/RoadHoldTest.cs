using UnityEditor;
using UnityEditor.SceneManagement;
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
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                TrackWorld world = TrackBuilder.Build();
                Physics.SyncTransforms();
                TrackData track = world.Track;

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

            EditorPrefs.DeleteKey("AlpineRush.CaptureShots");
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

    }
}
