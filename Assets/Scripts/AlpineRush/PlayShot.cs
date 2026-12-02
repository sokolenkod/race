#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlpineRush
{
    [InitializeOnLoad]
    static class PlayShotHook
    {
        static PlayShotHook()
        {
            EditorApplication.delayCall += PlayShot.TryStart;
            EditorApplication.update += PlayShot.Watch;
        }
    }

    public class PlayShot : MonoBehaviour
    {
        static bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            TryStart();
        }

        public static void TryStart()
        {
        }

        public static void Watch()
        {
            EditorPrefs.DeleteKey("AlpineRush.CaptureShots");
            EditorApplication.update -= Watch;
        }

        void Awake()
        {
            if (started)
            {
                Destroy(gameObject);
                return;
            }
            started = true;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (EditorPrefs.GetInt("AlpineRush.CaptureShots", 0) != 1)
            {
                Destroy(gameObject);
                return;
            }
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            string docs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs"));
            Directory.CreateDirectory(docs);
            int code = 0;
            yield return new WaitForSecondsRealtime(0.8f);
            var menuCam = Camera.main;
            if (menuCam == null)
            {
                Debug.LogError("SHOT menu camera missing");
                code = 1;
            }
            else
            {
                yield return Capture(Path.Combine(docs, "menu.png"), menuCam, FindCanvas("MenuCanvas"), 1920, 1080);
            }

            SceneManager.LoadScene(GameFlow.RaceScene);
            float wait = 0f;
            RaceManager race = null;
            while (wait < 25f)
            {
                race = UnityEngine.Object.FindAnyObjectByType<RaceManager>();
                if (race != null && race.Phase == RacePhase.Racing && race.Player != null && race.Player.Vehicle != null && race.Track != null)
                    break;
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (race == null || race.Player == null || race.Player.Vehicle == null || race.Track == null)
            {
                Debug.LogError("SHOT race was not ready");
                Finish(1);
                yield break;
            }

            var vehicle = race.Player.Vehicle;
            vehicle.Scripted = true;
            vehicle.ScriptedThrottle = 1f;
            float driven = 0f;
            while (driven < 6f && vehicle.SpeedKmh < 80f)
            {
                Steer(race.Track, race.Player, vehicle);
                driven += Time.deltaTime;
                yield return null;
            }
            Debug.Log("SHOT drive speed=" + vehicle.SpeedKmh.ToString("0") + " y=" + vehicle.transform.position.y.ToString("0.00"));

            yield return CaptureTop(race.Track, Path.Combine(docs, "track-top.png"));
            var raceCam = Camera.main;
            var hudCanvas = FindCanvas("RaceCanvas");
            if (raceCam == null)
            {
                Debug.LogError("SHOT race camera missing");
                code = 1;
            }
            else
            {
                yield return Capture(Path.Combine(docs, "track-chase.png"), raceCam, null, 1600, 900);
                yield return Capture(Path.Combine(docs, "hud.png"), raceCam, hudCanvas, 1920, 1080);
                race.SetPaused(true);
                yield return new WaitForEndOfFrame();
                yield return Capture(Path.Combine(docs, "pause.png"), raceCam, hudCanvas, 1920, 1080);
                race.SetPaused(false);
                var hud = UnityEngine.Object.FindAnyObjectByType<RaceHud>();
                if (hud != null) hud.ShowResults();
                yield return null;
                yield return Capture(Path.Combine(docs, "results.png"), raceCam, hudCanvas, 1920, 1080);
            }

            Finish(code);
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

        static IEnumerator CaptureTop(TrackData track, string path)
        {
            Bounds bounds = new Bounds(track.Samples[0].Position, Vector3.zero);
            for (int i = 0; i < track.Samples.Length; i++) bounds.Encapsulate(track.Samples[i].Position);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var cam = StyleKit.CreateCamera("TopShot", false);
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.02f;
            cam.transform.position = new Vector3(bounds.center.x, bounds.max.y + 160f, bounds.center.z);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 2000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.9f);
            yield return Capture(path, cam, null, 1600, 1600);
            RenderSettings.fog = fog;
            Destroy(cam.gameObject);
        }

        static IEnumerator Capture(string path, Camera cam, Canvas canvas, int width, int height)
        {
            if (cam == null) yield break;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderTexture previous = cam.targetTexture;
            RenderMode mode = RenderMode.ScreenSpaceOverlay;
            Camera canvasCam = null;
            cam.targetTexture = rt;
            if (canvas != null)
            {
                mode = canvas.renderMode;
                canvasCam = canvas.worldCamera;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1.2f;
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("SHOT wrote " + path);
            RenderTexture.active = null;
            cam.targetTexture = previous;
            if (canvas != null)
            {
                canvas.renderMode = mode;
                canvas.worldCamera = canvasCam;
            }
            Destroy(tex);
            Destroy(rt);
        }

        static Canvas FindCanvas(string canvasName)
        {
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvases[i].name == canvasName) return canvases[i];
            return null;
        }

        static void Finish(int code)
        {
            EditorPrefs.DeleteKey("AlpineRush.CaptureShots");
            EditorApplication.Exit(code);
        }
    }
}
#endif
