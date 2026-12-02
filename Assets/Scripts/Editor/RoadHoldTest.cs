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

                float startDistance = world.SpawnDistance + 8f;
                var raceGo = new GameObject("RoadHoldRace");
                var race = raceGo.AddComponent<RaceManager>();
                var car = new GameObject("RoadHoldCar");
                var racer = car.AddComponent<Racer>();
                var vehicle = car.AddComponent<ArcadeVehicle>();
                racer.Vehicle = vehicle;
                racer.IsPlayer = true;
                racer.RacerName = "Hold";
                racer.TrackDistance = startDistance;
                vehicle.IsPlayer = true;
                vehicle.Scripted = true;
                vehicle.ScriptedThrottle = 1f;
                vehicle.MaxSpeed = 36f;
                vehicle.Acceleration = 16f;
                vehicle.EnsureReady();
                race.BeginImmediate(track, racer);

                TrackSupport.PoseOnRoad(track, startDistance, 0f, out Vector3 start, out Quaternion rotation);
                vehicle.Place(start, rotation, 18f);
                racer.TrackDistance = startDistance;

                bool fell = false;
                float lowest = 10f;
                const float dt = 0.02f;
                for (int step = 0; step < 250; step++)
                {
                    vehicle.Step(dt);
                    float along = track.StableProject(car.transform.position, racer.TrackDistance);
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

                car.SetActive(false);

                var aiGo = new GameObject("RoadHoldAi");
                var aiRacer = aiGo.AddComponent<Racer>();
                var aiVehicle = aiGo.AddComponent<ArcadeVehicle>();
                var ai = aiGo.AddComponent<AiDriver>();
                aiRacer.Vehicle = aiVehicle;
                aiRacer.RacerName = "Novak";
                aiRacer.NextCheckpoint = 1;
                aiRacer.TrackDistance = startDistance + 14f;
                aiVehicle.IsPlayer = false;
                aiVehicle.MaxSpeed = 62f;
                aiVehicle.Acceleration = 26f;
                aiVehicle.EnsureReady();
                ai.SpeedScale = 1f;
                ai.Skill = 1f;
                ai.Aggression = 0.4f;
                race.Racers.Add(aiRacer);
                TrackSupport.PoseOnRoad(track, aiRacer.TrackDistance, 2.2f, out Vector3 aiPos, out Quaternion aiRot);
                aiVehicle.Place(aiPos, aiRot, 22f);

                bool aiFell = false;
                float aiLowest = 10f;
                int aiSteps = 0;
                for (; aiSteps < 11000 && aiRacer.CompletedLaps < 1; aiSteps++)
                {
                    float before = aiRacer.TrackDistance;
                    ai.Tick(dt);
                    aiVehicle.Step(dt);
                    float along = track.StableProject(aiGo.transform.position, aiRacer.TrackDistance);
                    aiRacer.TrackDistance = along;
                    Award(aiRacer, track, before, along);
                    var sample = track.SampleAtDistance(along);
                    Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                    float above = Vector3.Dot(aiGo.transform.position - sample.Position, normal);
                    if (above < aiLowest) aiLowest = above;
                    if (aiGo.transform.position.y < -12f || aiVehicle.RecoveryCount > 2)
                    {
                        aiFell = true;
                        break;
                    }
                }

                bool rayOk = misses <= Mathf.Max(2, checks / 40);
                bool held = !fell && lowest > -0.45f && vehicle.RecoveryCount == 0;
                bool closed = world.Closure < 4f;
                bool lapped = aiRacer.CompletedLaps >= 1 && !aiFell;
                if (!rayOk || !held || !closed || !lapped)
                {
                    Debug.LogError("ROAD HOLD FAIL checks=" + checks + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.00")
                        + " lowest=" + lowest.ToString("0.00")
                        + " fell=" + fell
                        + " closure=" + world.Closure.ToString("0.00")
                        + " length=" + track.Length.ToString("0")
                        + " aiLap=" + aiRacer.CompletedLaps
                        + " aiSteps=" + aiSteps
                        + " aiLowest=" + aiLowest.ToString("0.00")
                        + " aiFell=" + aiFell
                        + " aiCp=" + aiRacer.NextCheckpoint
                        + " aiDist=" + aiRacer.TrackDistance.ToString("0")
                        + " aiWhy=" + aiVehicle.LastRecovery
                        + " aiSpeed=" + aiVehicle.ForwardSpeed.ToString("0.0"));
                    code = 1;
                }
                else
                {
                    Debug.Log("ROAD HOLD OK checks=" + checks + " misses=" + misses
                        + " worstGap=" + worstGap.ToString("0.00")
                        + " lowest=" + lowest.ToString("0.00")
                        + " closure=" + world.Closure.ToString("0.00")
                        + " length=" + track.Length.ToString("0")
                        + " aiSteps=" + aiSteps
                        + " aiLapTime=" + (aiSteps * dt).ToString("0.0"));
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("ROAD HOLD EXCEPTION " + ex);
                code = 1;
            }

            EditorApplication.Exit(code);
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
