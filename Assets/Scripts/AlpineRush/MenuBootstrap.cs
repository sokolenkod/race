using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlpineRush
{
    public class MenuBootstrap : MonoBehaviour
    {
        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            PropLibrary.EnsureLoaded();
            StyleKit.ApplyAtmosphere(false);
            BuildDiorama();
            BuildUi();
            var music = gameObject.AddComponent<MusicBed>();
            music.Gain = 0.11f;
        }

        void BuildDiorama()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "MenuGround";
            ground.transform.localScale = new Vector3(28f, 1f, 28f);
            var grass = StyleKit.Lit(new Color(0.45f, 0.62f, 0.32f), 0.04f, 0f, StyleKit.GrassTex());
            grass.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
            ground.GetComponent<Renderer>().sharedMaterial = grass;
            var rockMat = StyleKit.Lit(new Color(0.42f, 0.4f, 0.38f), 0.1f, 0f);
            var snowMat = StyleKit.Lit(new Color(0.9f, 0.93f, 0.95f), 0.15f, 0f);
            for (int i = 0; i < 7; i++)
            {
                float ang = -40f + i * 28f;
                float rad = 18f + (i % 2) * 6f;
                var peak = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(peak.GetComponent<Collider>());
                peak.transform.position = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * rad, 0f, Mathf.Cos(ang * Mathf.Deg2Rad) * rad + 6f);
                float height = 7f + (i % 3) * 3.5f;
                peak.transform.localScale = new Vector3(6f + i, height, 6f + i);
                peak.GetComponent<Renderer>().sharedMaterial = i % 3 == 0 ? snowMat : rockMat;
            }

            if (PropLibrary.Trees.Count > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = -7f + i * 2.4f;
                    var tree = PropLibrary.SpawnProp(PropLibrary.Trees[i % PropLibrary.Trees.Count], 4f + (i % 3));
                    tree.transform.position = new Vector3(x, 0f, 4.5f + (i % 2));
                }
            }

            var podium = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            podium.transform.position = new Vector3(3.1f, 0.08f, 0.4f);
            podium.transform.localScale = new Vector3(5.4f, 0.08f, 5.4f);
            var pad = StyleKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.45f, 0.04f, StyleKit.AsphaltTex());
            pad.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            podium.GetComponent<Renderer>().sharedMaterial = pad;

            var pivot = new GameObject("Showcase");
            pivot.transform.position = new Vector3(3.1f, 0.2f, 0.4f);
            pivot.transform.rotation = Quaternion.Euler(0f, 210f, 0f);
            var car = PropLibrary.SpawnCarVisual("race", 4.5f);
            car.transform.SetParent(pivot.transform, true);
            var seated = MeshUtil.WorldBounds(car);
            car.transform.position += new Vector3(-seated.center.x, 0.28f - seated.min.y, -seated.center.z);
            pivot.AddComponent<ShowcaseSpin>();

            var cam = StyleKit.CreateCamera("MenuCamera", true);
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(-0.4f, 1.85f, -7.4f);
            cam.transform.LookAt(new Vector3(3.1f, 0.85f, 0.4f));
            cam.fieldOfView = 38f;
        }

        public void BuildUi()
        {
            UiFactory.EnsureEventSystem();
            var canvas = UiFactory.CreateOverlay("MenuCanvas", 30);
            var card = UiFactory.Panel(canvas.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(48f, 48f), new Vector2(680f, -48f), UiFactory.PanelColor);
            var accent = UiFactory.Panel(card, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f), UiFactory.Accent);
            accent.SetAsFirstSibling();
            var title = UiFactory.CreateText(card, "ALPINE RUSH", 78, TextAnchor.UpperLeft, UiFactory.Accent);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(48f, -48f);
            title.rectTransform.sizeDelta = new Vector2(-80f, 92f);
            var sub = UiFactory.CreateText(card, "STADIUM", 28, TextAnchor.UpperLeft, UiFactory.Cyan);
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(52f, -140f);
            sub.rectTransform.sizeDelta = new Vector2(-90f, 40f);

            var start = UiFactory.CreateButton(card, "Start Game", new Vector2(520f, 76f), GameFlow.StartRace, true);
            var startRect = start.GetComponent<RectTransform>();
            startRect.anchorMin = new Vector2(0f, 1f);
            startRect.anchorMax = new Vector2(0f, 1f);
            startRect.pivot = new Vector2(0f, 1f);
            startRect.anchoredPosition = new Vector2(48f, -220f);

            var quit = UiFactory.CreateButton(card, "Quit", new Vector2(520f, 76f), GameFlow.Quit);
            var quitRect = quit.GetComponent<RectTransform>();
            quitRect.anchorMin = new Vector2(0f, 1f);
            quitRect.anchorMax = new Vector2(0f, 1f);
            quitRect.pivot = new Vector2(0f, 1f);
            quitRect.anchoredPosition = new Vector2(48f, -316f);

            var help = UiFactory.CreateText(card,
                "WASD to drive\nSpace handbrake    Shift nitro\nOrange pads give a boost\nR or Backspace respawns\nDelete or Enter restarts\n\n3 laps    3 rivals    best time is saved",
                26, TextAnchor.UpperLeft, new Color(0.82f, 0.88f, 0.92f));
            help.rectTransform.anchorMin = new Vector2(0f, 0f);
            help.rectTransform.anchorMax = new Vector2(1f, 1f);
            help.rectTransform.offsetMin = new Vector2(48f, 48f);
            help.rectTransform.offsetMax = new Vector2(-40f, -430f);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(start.gameObject);
        }
    }

    public class ShowcaseSpin : MonoBehaviour
    {
        void Update()
        {
            transform.Rotate(0f, 22f * Time.deltaTime, 0f, Space.World);
        }
    }
}
