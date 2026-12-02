using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlpineRush
{
    public static class StyleKit
    {
        static Shader lit;
        static Shader unlit;
        static Shader particle;

        public static Shader LitShader => lit != null ? lit : lit = Shader.Find("Universal Render Pipeline/Lit");
        public static Shader UnlitShader => unlit != null ? unlit : unlit = Shader.Find("Universal Render Pipeline/Unlit");
        public static Shader ParticleShader => particle != null ? particle : particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        public static Material Lit(Color color, float smoothness, float metallic, Texture tex = null)
        {
            var shader = LitShader != null ? LitShader : Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            return mat;
        }

        public static Material Unlit(Color color)
        {
            var shader = UnlitShader != null ? UnlitShader : Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.enableInstancing = true;
            return mat;
        }

        public static Material Emissive(Color color, float intensity)
        {
            var mat = Lit(color, 0.4f, 0f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return mat;
        }

        public static Material Particle(Color color)
        {
            var shader = ParticleShader != null ? ParticleShader : UnlitShader;
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }

        public static Texture2D Noise(int size, Color a, Color b, float frequency, int seed, bool streaks = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var rng = new System.Random(seed);
            float ox = (float)rng.NextDouble() * 40f;
            float oy = (float)rng.NextDouble() * 40f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(ox + x * frequency, oy + y * frequency);
                    n += 0.35f * Mathf.PerlinNoise(ox + x * frequency * 3.1f, oy + y * frequency * 3.1f);
                    n /= 1.35f;
                    if (streaks) n = Mathf.Clamp01(n * 0.85f + 0.08f * Mathf.Sin(x * 0.7f + n * 6f));
                    tex.SetPixel(x, y, Color.Lerp(a, b, n));
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.Apply();
            return tex;
        }

        static Texture2D asphaltTex;
        static Texture2D kerbTex;
        static Texture2D grassTex;
        static Texture2D concreteTex;

        public static Texture2D AsphaltTex()
        {
            if (asphaltTex != null) return asphaltTex;
            asphaltTex = Noise(256, new Color(0.16f, 0.16f, 0.17f), new Color(0.28f, 0.28f, 0.3f), 0.045f, 11, true);
            return asphaltTex;
        }

        public static Texture2D GrassTex()
        {
            if (grassTex != null) return grassTex;
            grassTex = Noise(256, new Color(0.28f, 0.42f, 0.18f), new Color(0.48f, 0.66f, 0.28f), 0.03f, 19);
            return grassTex;
        }

        public static Texture2D ConcreteTex()
        {
            if (concreteTex != null) return concreteTex;
            concreteTex = Noise(128, new Color(0.55f, 0.56f, 0.57f), new Color(0.7f, 0.71f, 0.7f), 0.05f, 23);
            return concreteTex;
        }

        public static Texture2D KerbTex()
        {
            if (kerbTex != null) return kerbTex;
            kerbTex = new Texture2D(64, 8, TextureFormat.RGBA32, false);
            var red = new Color(0.82f, 0.08f, 0.08f);
            var white = new Color(0.95f, 0.95f, 0.95f);
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 64; x++)
                    kerbTex.SetPixel(x, y, (x / 8) % 2 == 0 ? red : white);
            }
            kerbTex.wrapMode = TextureWrapMode.Repeat;
            kerbTex.filterMode = FilterMode.Point;
            kerbTex.Apply();
            return kerbTex;
        }

        public static void ApplyAtmosphere(bool race)
        {
            Vector3 sunEuler = new Vector3(46f, -36f, 0f);
            var sky = Shader.Find("AlpineRush/StadiumSky");
            if (sky == null) sky = Shader.Find("Skybox/Procedural");
            if (sky != null)
            {
                var mat = new Material(sky);
                if (mat.HasProperty("_SunSize"))
                {
                    mat.SetFloat("_SunSize", 0.04f);
                    mat.SetFloat("_AtmosphereThickness", race ? 1.05f : 1.2f);
                    mat.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.86f));
                    mat.SetColor("_GroundColor", new Color(0.36f, 0.42f, 0.34f));
                    mat.SetFloat("_Exposure", 1.15f);
                }
                if (mat.HasProperty("_SunDir"))
                {
                    Vector3 dir = -(Quaternion.Euler(sunEuler) * Vector3.forward);
                    mat.SetVector("_SunDir", new Vector4(dir.x, dir.y, dir.z, 0f));
                }
                RenderSettings.skybox = mat;
            }

            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
            RenderSettings.fogStartDistance = race ? 280f : 28f;
            RenderSettings.fogEndDistance = race ? 1400f : 180f;
            RenderSettings.reflectionIntensity = 0.6f;

            QualitySettings.shadowDistance = race ? 700f : 90f;
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowCascades = 2;

            var sunGo = new GameObject("Sun");
            var light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.intensity = race ? 1.65f : 1.35f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.78f;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            sunGo.transform.rotation = Quaternion.Euler(46f, -36f, 0f);
            RenderSettings.sun = light;
            sunGo.AddComponent<UniversalAdditionalLightData>();

            var fillGo = new GameObject("Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.65f, 0.75f, 0.95f);
            fill.intensity = 0.38f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(28f, 140f, 0f);
            fillGo.AddComponent<UniversalAdditionalLightData>();

            var volumeGo = new GameObject("PostProcessing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = volume.profile;

            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(race ? 0.72f : 0.9f);
            bloom.intensity.Override(race ? 1.15f : 0.55f);
            bloom.scatter.Override(0.72f);

            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(race ? 0.28f : 0.18f);
            color.contrast.Override(race ? 22f : 16f);
            color.saturation.Override(race ? 18f : 14f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.42f);

            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
        }

        public static Camera CreateCamera(string name, bool post)
        {
            var go = new GameObject(name);
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 900f;
            cam.fieldOfView = 64f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = post;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            int blip = 1 << AlpineLayers.MinimapBlip;
            cam.cullingMask = post ? ~blip : ~0;
            return cam;
        }
    }
}
