using System.Collections.Generic;
using UnityEngine;

namespace AlpineRush
{
    public struct TrackSample
    {
        public Vector3 Position;
        public Vector3 Tangent;
        public Vector3 Right;
        public Vector3 Normal;
        public float Distance;
        public float Curvature;
        public float Launch;
    }

    public sealed class TrackData
    {
        public TrackSample[] Samples;
        public float Length;
        public float HalfWidth = 8.75f;
        public float Shoulder = 0.6f;
        public float[] CheckpointDistances;
        public const int CheckpointCount = 12;

        readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        const float Cell = 28f;

        public static TrackData Seal(List<TrackSample> samples, float halfWidth)
        {
            var data = new TrackData();
            data.HalfWidth = halfWidth;
            data.Samples = samples.ToArray();
            int n = data.Samples.Length;
            float length = 0f;
            for (int i = 0; i < n; i++)
            {
                data.Samples[i].Distance = length;
                int next = (i + 1) % n;
                length += Vector3.Distance(data.Samples[i].Position, data.Samples[next].Position);
            }
            data.Length = length;
            data.CheckpointDistances = new float[CheckpointCount];
            for (int i = 0; i < CheckpointCount; i++)
                data.CheckpointDistances[i] = data.Length * i / CheckpointCount;

            for (int i = 0; i < n; i++)
            {
                long key = Key(data.Samples[i].Position.x, data.Samples[i].Position.z);
                if (!data.grid.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    data.grid[key] = list;
                }
                list.Add(i);
            }
            return data;
        }

        public TrackSample SampleAtDistance(float distance)
        {
            distance = Mathf.Repeat(distance, Length);
            int lo = 0;
            int hi = Samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (Samples[mid].Distance < distance) lo = mid + 1;
                else hi = mid;
            }
            int i1 = lo % Samples.Length;
            int i0 = (i1 - 1 + Samples.Length) % Samples.Length;
            float d0 = Samples[i0].Distance;
            float d1 = Samples[i1].Distance;
            if (d1 < d0) d1 += Length;
            float span = Mathf.Max(0.0001f, d1 - d0);
            float u = Mathf.Clamp01((distance < d0 ? distance + Length : distance) - d0) / span;
            TrackSample a = Samples[i0];
            TrackSample b = Samples[i1];
            a.Position = Vector3.Lerp(a.Position, b.Position, u);
            a.Tangent = Vector3.Slerp(a.Tangent, b.Tangent, u).normalized;
            a.Right = Vector3.Slerp(a.Right, b.Right, u).normalized;
            a.Normal = Vector3.Slerp(a.Normal, b.Normal, u).normalized;
            a.Distance = distance;
            a.Curvature = Mathf.Lerp(a.Curvature, b.Curvature, u);
            a.Launch = Mathf.Max(a.Launch, b.Launch);
            return a;
        }

        public float StableProject(Vector3 world, float current)
        {
            float projected = Project(world, current);
            float keep = (SampleAtDistance(current).Position - world).sqrMagnitude;
            float jump = (SampleAtDistance(projected).Position - world).sqrMagnitude;
            return jump + 0.04f < keep ? projected : current;
        }

        public float Project(Vector3 world, float hint)
        {
            hint = Mathf.Repeat(hint, Length);
            int center = IndexAtDistance(hint);
            int best = center;
            float bestD = float.MaxValue;
            int span = 48;
            for (int k = -span; k <= span; k++)
            {
                int i = (center + k + Samples.Length * 4) % Samples.Length;
                float d = (Samples[i].Position - world).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            if (bestD > 40f * 40f)
            {
                for (int i = 0; i < Samples.Length; i++)
                {
                    float d = (Samples[i].Position - world).sqrMagnitude;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = i;
                    }
                }
            }

            return Samples[best].Distance;
        }

        public int NearestIndex(float x, float z)
        {
            int cx = Mathf.FloorToInt(x / Cell);
            int cz = Mathf.FloorToInt(z / Cell);
            int best = 0;
            float bestD = float.MaxValue;
            for (int r = 0; r < 24; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        if (!grid.TryGetValue(KeyOf(cx + dx, cz + dz), out var list)) continue;
                        for (int n = 0; n < list.Count; n++)
                        {
                            int i = list[n];
                            float ddx = Samples[i].Position.x - x;
                            float ddz = Samples[i].Position.z - z;
                            float d = ddx * ddx + ddz * ddz;
                            if (d < bestD)
                            {
                                bestD = d;
                                best = i;
                            }
                        }
                    }
                }

                if (bestD < float.MaxValue && r * Cell >= Mathf.Sqrt(bestD)) return best;
            }

            return best;
        }

        public int IndexAtDistance(float distance)
        {
            distance = Mathf.Repeat(distance, Length);
            int lo = 0;
            int hi = Samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (Samples[mid].Distance < distance) lo = mid + 1;
                else hi = mid;
            }
            int i1 = lo % Samples.Length;
            int i0 = (i1 - 1 + Samples.Length) % Samples.Length;
            float wrap0 = Mathf.Min(Mathf.Abs(Samples[i0].Distance - distance), Mathf.Abs(Length - Mathf.Abs(Samples[i0].Distance - distance)));
            float wrap1 = Mathf.Min(Mathf.Abs(Samples[i1].Distance - distance), Mathf.Abs(Length - Mathf.Abs(Samples[i1].Distance - distance)));
            return wrap0 <= wrap1 ? i0 : i1;
        }

        static long Key(float x, float z)
        {
            return KeyOf(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
        }

        static long KeyOf(int cx, int cz)
        {
            return ((long)cx << 32) ^ (uint)cz;
        }
    }
}
