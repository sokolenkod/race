using UnityEngine;

namespace AlpineRush
{
    public class CarFx : MonoBehaviour
    {
        ArcadeVehicle vehicle;
        ParticleSystem smoke;
        ParticleSystem flame;

        void Awake()
        {
            vehicle = GetComponent<ArcadeVehicle>();
            smoke = Make(new Color(0.85f, 0.85f, 0.88f, 0.45f), 0.55f, 1.4f, new Vector3(0f, 0.25f, -1.6f), 3.2f);
            flame = Make(new Color(1f, 0.45f, 0.05f, 0.9f), 0.22f, 0.55f, new Vector3(0f, 0.35f, -1.9f), 8f);
        }

        ParticleSystem Make(Color color, float size, float life, Vector3 local, float speed)
        {
            var go = new GameObject(color.r > 0.9f && color.g < 0.6f ? "Flame" : "Smoke");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startColor = color;
            main.startSize = size;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = StyleKit.Particle(color);
            ps.Stop();
            return ps;
        }

        void Update()
        {
            if (vehicle == null) return;
            SetRate(smoke, vehicle.IsDrifting ? 36f : 0f);
            bool boost = vehicle.NitroActive || vehicle.BoostKick > 0.05f;
            SetRate(flame, boost ? 70f : 0f);
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            if (rate > 1f && !ps.isPlaying) ps.Play();
            if (rate <= 1f && ps.isPlaying) ps.Stop();
        }
    }

    public class SpeedLines : MonoBehaviour
    {
        public ArcadeVehicle Vehicle;
        LineRenderer[] lines;

        void Awake()
        {
            lines = new LineRenderer[14];
            for (int i = 0; i < lines.Length; i++)
            {
                var go = new GameObject("SpeedLine");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.startWidth = 0.03f;
                line.endWidth = 0.01f;
                line.material = StyleKit.Unlit(new Color(1f, 1f, 1f, 0.35f));
                line.numCapVertices = 0;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                lines[i] = line;
            }
        }

        void LateUpdate()
        {
            float speed = Vehicle != null ? Vehicle.Speed01 : 0f;
            float show = Mathf.Clamp01((speed - 0.45f) / 0.4f);
            if (Vehicle != null && (Vehicle.NitroActive || Vehicle.BoostKick > 0.1f)) show = 1f;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                line.enabled = show > 0.05f;
                if (!line.enabled) continue;
                float ang = (i / (float)lines.Length) * Mathf.PI * 2f + Time.time * 0.4f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.35f, 1.2f).normalized;
                Vector3 origin = transform.position + transform.rotation * (dir * 2.2f + Vector3.forward * 3f);
                line.SetPosition(0, origin);
                line.SetPosition(1, origin + transform.forward * Mathf.Lerp(1.2f, 4.5f, show));
                var color = new Color(1f, 1f, 1f, 0.28f * show);
                line.startColor = color;
                line.endColor = new Color(1f, 1f, 1f, 0f);
            }
        }
    }
}
