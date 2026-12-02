using UnityEngine;

namespace AlpineRush
{
    public sealed class TrackWorld
    {
        public TrackData Track;
        public StartLights Lights;
        public float SpawnDistance = 40f;
        public float Closure;
    }

    public static class TrackBuilder
    {
        public static TrackWorld Build()
        {
            return StadiumTrack.Build();
        }
    }
}
