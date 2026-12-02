using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AlpineRush
{
    public class RaceBootstrap : MonoBehaviour
    {
        struct Entry
        {
            public string Name;
            public string Model;
            public Color Color;
            public bool Player;
            public float Speed;
            public float Aggression;
            public float Skill;
            public float Line;
        }

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.033f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Physics.queriesHitBackfaces = true;

            var cam = StyleKit.CreateCamera("RaceCamera", true);
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(0f, 8f, -18f);
            cam.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
            var chase = cam.gameObject.AddComponent<ChaseCamera>();
            cam.gameObject.AddComponent<SpeedLines>();

            var hud = gameObject.AddComponent<RaceHud>();
            hud.ShowLoading();
            yield return null;

            TrackWorld world = TrackBuilder.Build();
            Physics.SyncTransforms();
            yield return null;
            Physics.SyncTransforms();

            StyleKit.ApplyAtmosphere(true);
            var racers = SpawnField(world.Track, world.SpawnDistance);
            var manager = gameObject.AddComponent<RaceManager>();
            hud.Build(manager);
            chase.Target = racers[0].transform;
            chase.Vehicle = racers[0].Vehicle;
            var lines = cam.GetComponent<SpeedLines>();
            if (lines != null) lines.Vehicle = racers[0].Vehicle;
            cam.transform.position = racers[0].transform.position - racers[0].transform.forward * 8f + Vector3.up * 3.5f;
            cam.transform.LookAt(racers[0].transform.position + Vector3.up);
            SetupMinimap(racers[0], hud.MinimapImage);
            gameObject.AddComponent<MusicBed>();
            Physics.SyncTransforms();
            manager.Begin(racers, world.Track, world.Lights, hud);
        }

        static List<Racer> SpawnField(TrackData track, float spawnDistance)
        {
            var entries = new[]
            {
                new Entry { Name = "You", Model = "race", Color = new Color(1f, 0.82f, 0.2f), Player = true, Speed = 1f, Line = -2.4f },
                new Entry { Name = "Novak", Model = "sedan-sports", Color = new Color(0.2f, 0.85f, 1f), Speed = 0.98f, Aggression = 0.62f, Skill = 0.84f, Line = 2.2f },
                new Entry { Name = "Horak", Model = "hatchback-sports", Color = new Color(1f, 0.45f, 0.15f), Speed = 0.94f, Aggression = 0.34f, Skill = 0.9f, Line = -0.5f },
                new Entry { Name = "Berg", Model = "suv", Color = new Color(0.85f, 0.3f, 0.95f), Speed = 1.02f, Aggression = 0.88f, Skill = 0.58f, Line = 3.4f }
            };

            var racers = new List<Racer>();
            for (int i = 0; i < entries.Length; i++)
            {
                float distance = spawnDistance + 6f + i * 9f;
                float side = entries[i].Line;
                var go = new GameObject(entries[i].Name);
                var racer = go.AddComponent<Racer>();
                var vehicle = go.AddComponent<ArcadeVehicle>();
                racer.RacerName = entries[i].Name;
                racer.IsPlayer = entries[i].Player;
                racer.Color = entries[i].Color;
                racer.Vehicle = vehicle;
                racer.TrackDistance = distance;
                racer.NextCheckpoint = 1;
                vehicle.IsPlayer = entries[i].Player;
                vehicle.MaxSpeed = entries[i].Player ? 76f : 68f;
                vehicle.NitroSpeed = entries[i].Player ? 94f : 82f;
                vehicle.Acceleration = entries[i].Player ? 32f : 26f;

                var model = PropLibrary.SpawnCarVisual(entries[i].Model, 4.35f);
                model.name = "Model";
                model.transform.SetParent(go.transform, true);

                var visual = go.AddComponent<CarVisual>();
                visual.Bind(vehicle, entries[i].Color);
                go.AddComponent<CarFx>();
                var audio = go.AddComponent<VehicleAudio>();
                audio.Setup(vehicle, entries[i].Player);
                if (!entries[i].Player)
                {
                    var ai = go.AddComponent<AiDriver>();
                    ai.SpeedScale = entries[i].Speed;
                    ai.Aggression = entries[i].Aggression;
                    ai.Skill = entries[i].Skill;
                    ai.LineOffset = entries[i].Line * 0.35f;
                }

                TrackSupport.PoseOnRoad(track, distance, side, out Vector3 seated, out Quaternion rotation);
                vehicle.Place(seated, rotation, 0f);
                racers.Add(racer);
            }

            return racers;
        }

        static void SetupMinimap(Racer player, RawImage image)
        {
            var rt = new RenderTexture(256, 256, 16) { name = "MinimapRT", antiAliasing = 1 };
            var cam = StyleKit.CreateCamera("MinimapCamera", false);
            cam.orthographic = true;
            cam.orthographicSize = 85f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.16f, 0.14f, 1f);
            cam.targetTexture = rt;
            cam.cullingMask = ~0;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.renderPostProcessing = false;
                data.renderShadows = false;
            }
            var follow = cam.gameObject.AddComponent<MinimapCamera>();
            follow.Target = player.transform;
            if (image != null) image.texture = rt;
        }
    }
}
