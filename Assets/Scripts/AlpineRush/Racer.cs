using UnityEngine;

namespace AlpineRush
{
    public class Racer : MonoBehaviour
    {
        public string RacerName = "Racer";
        public bool IsPlayer;
        public Color Color = Color.white;
        public int CompletedLaps;
        public int CheckpointIndex;
        public int NextCheckpoint = 1;
        public bool Finished;
        public float FinishTime;
        public float BestLap;
        public float LastLap;
        public float LapStartTime;
        public float TrackDistance;
        public ArcadeVehicle Vehicle;

        public float ProgressDistance()
        {
            var race = RaceManager.Instance;
            if (race == null || race.Track == null) return 0f;
            var track = race.Track;
            if (Finished) return track.Length * race.TotalLaps + 50f;
            float cp = track.CheckpointDistances[CheckpointIndex];
            float next = NextCheckpoint == 0 ? track.Length : track.CheckpointDistances[NextCheckpoint];
            float sector = next - cp;
            if (sector < 1f) sector = Mathf.Max(1f, track.Length - cp);
            float travelled = TrackDistance - cp;
            if (travelled < -1f) travelled += track.Length;
            travelled = Mathf.Clamp(travelled, 0f, sector);
            return CompletedLaps * track.Length + cp + travelled;
        }

        public float SortScore()
        {
            if (Finished) return 1000000f - FinishTime;
            return ProgressDistance();
        }

        public void PassCheckpoint(int index)
        {
            var race = RaceManager.Instance;
            if (race == null || Finished) return;
            if (race.Phase != RacePhase.Racing) return;
            if (index != NextCheckpoint) return;

            if (race.Track != null)
                TrackDistance = race.Track.CheckpointDistances[index];
            float now = race.RaceTime;
            float split = now - LapStartTime;
            CheckpointIndex = index;
            NextCheckpoint = (index + 1) % RaceManager.CheckpointCount;
            if (index == 0)
            {
                float lap = split;
                LastLap = lap;
                if (CompletedLaps == 0 || lap < BestLap || BestLap <= 0f) BestLap = lap;
                float previousBest = Records.BestLap;
                bool hadBestLap = previousBest > 0.05f;
                Records.NoteLap(lap);
                LapStartTime = now;
                CompletedLaps++;
                if (IsPlayer)
                {
                    Sfx.Play(race.LapChime, 0.55f);
                    race.AnnounceSplit(lap, hadBestLap ? lap - previousBest : 0f, hadBestLap);
                }
                if (CompletedLaps >= race.TotalLaps)
                {
                    Finished = true;
                    FinishTime = now;
                    race.NotifyFinished(this);
                }
            }
            else if (IsPlayer)
            {
                bool hadBest = Records.NoteSplit(index, split, out float delta);
                race.AnnounceSplit(split, hadBest ? delta : 0f, hadBest);
                Sfx.Play(race.CheckpointBlip, 0.28f);
            }
        }
    }

    public static class Records
    {
        public static float BestLap;
        static readonly float[] bestSplits = new float[RaceManager.CheckpointCount];
        static bool loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            BestLap = PlayerPrefs.GetFloat("AlpineRush.BestLap", 0f);
            for (int i = 0; i < bestSplits.Length; i++)
                bestSplits[i] = PlayerPrefs.GetFloat("AlpineRush.Split" + i, 0f);
        }

        static void Save()
        {
            PlayerPrefs.SetFloat("AlpineRush.BestLap", BestLap);
            for (int i = 0; i < bestSplits.Length; i++)
                PlayerPrefs.SetFloat("AlpineRush.Split" + i, bestSplits[i]);
            PlayerPrefs.Save();
        }

        public static void NoteLap(float lap)
        {
            if (lap <= 0.2f) return;
            Load();
            if (BestLap <= 0f || lap < BestLap)
            {
                BestLap = lap;
                Save();
            }
        }

        public static bool NoteSplit(int index, float time, out float delta)
        {
            delta = 0f;
            if (index < 0 || index >= bestSplits.Length || time <= 0f) return false;
            float best = bestSplits[index];
            bool has = best > 0.05f;
            delta = has ? time - best : 0f;
            if (!has || time < best)
            {
                bestSplits[index] = time;
                Save();
            }
            return has;
        }
    }
}
