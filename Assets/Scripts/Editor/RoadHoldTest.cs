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
                Physics.queriesHitBackfaces = true;
                TrackWorld world = TrackBuilder.Build();
                Physics.SyncTransforms();
                TrackData track = world.Track;

                int checks = 0;
                int misses = 0;
                float worstGap = 0f;
                for (int i = 0; i < track.Samples.Length; i += 3)
                {
                    checks++;
                    var sample = track.Samples[i];
                    Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                    Vector3 origin = sample.Position + normal * 12f;
                    if (!Physics.Raycast(origin, -normal, out RaycastHit hit, 36f, 1 << AlpineLayers.Road, QueryTriggerInteraction.Ignore))
                    {
                        misses++;
                        continue;
                    }

                    float gap = Mathf.Abs(hit.distance - 12f);
                    if (gap > worstGap) worstGap = gap;
                    if (gap > 1.6f || Vector3.Dot(hit.normal, normal) < 0.2f) misses++;
                }

                var raceGo = new GameObject("RoadHoldRace");
                var race = raceGo.AddComponent<RaceManager>();
                var car = new GameObject("RoadHoldCar");
                var racer = car.AddComponent<Racer>();
                var vehicle = car.AddComponent<ArcadeVehicle>();
                racer.Vehicle = vehicle;
                racer.IsPlayer = true;
                racer.RacerName = "Hold";
                racer.TrackDistance = 24f;
                vehicle.IsPlayer = true;
                vehicle.Scripted = true;
                vehicle.ScriptedThrottle = 1f;
                vehicle.MaxSpeed = 36f;
                vehicle.Acceleration = 16f;
                vehicle.EnsureReady();
                race.BeginImmediate(track, racer);

                TrackSupport.PoseOnRoad(track, 24f, 0f, out Vector3 start, out Quaternion rotation);
                vehicle.Place(start, rotation, 18f);
                racer.TrackDistance = 24f;

                bool fell = false;
                float lowest = 10f;
                const float dt = 0.02f;
                const int steps = 250;
                for (int step = 0; step < steps; step++)
                {
                    vehicle.Step(dt);
                    float along = track.Project(car.transform.position, racer.TrackDistance);
                    racer.TrackDistance = along;
                    var sample = track.SampleAtDistance(along);
                    Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                    float above = Vector3.Dot(car.transform.position - sample.Position, normal);
                    if (above < lowest) lowest = above;
                    if (above < -1.5f)
                    {
                        fell = true;
                        break;
                    }
                }

                bool rayOk = misses <= Mathf.Max(2, checks / 50);
                bool held = !fell && lowest > -0.35f && vehicle.RecoveryCount == 0;
                if (!rayOk || !held)
                {
                    Debug.LogError("ROAD HOLD FAIL checks=" + checks + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.00")
                        + " lowest=" + lowest.ToString("0.00")
                        + " fell=" + fell
                        + " recoveries=" + vehicle.RecoveryCount
                        + " y=" + car.transform.position.y.ToString("0.00"));
                    code = 1;
                }
                else
                {
                    Debug.Log("ROAD HOLD OK checks=" + checks + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.00")
                        + " lowest=" + lowest.ToString("0.00")
                        + " y=" + car.transform.position.y.ToString("0.00"));
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("ROAD HOLD EXCEPTION " + ex);
                code = 1;
            }

            EditorApplication.Exit(code);
        }
    }
}
