Shader "AlpineRush/StadiumSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.16, 0.42, 0.82, 1)
        _Horizon ("Horizon", Color) = (0.78, 0.88, 0.96, 1)
        _Ground ("Ground", Color) = (0.42, 0.48, 0.44, 1)
        _Cloud ("Cloud", Color) = (1, 1, 1, 1)
        _SunDir ("Sun", Vector) = (0.4, 0.55, 0.3, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Top;
            fixed4 _Horizon;
            fixed4 _Ground;
            fixed4 _Cloud;
            float4 _SunDir;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i);
                float b = hash(i + float2(1, 0));
                float c = hash(i + float2(0, 1));
                float d = hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = saturate(dir.y * 0.85 + 0.18);
                fixed3 sky = lerp(_Horizon.rgb, _Top.rgb, pow(h, 0.85));
                if (dir.y < 0.0)
                    sky = lerp(_Horizon.rgb, _Ground.rgb, saturate(-dir.y * 2.2));

                float2 cloudUv = dir.xz / max(0.18, dir.y + 0.35);
                float n = noise(cloudUv * 3.2);
                n += 0.5 * noise(cloudUv * 7.5 + 4.0);
                float cloud = saturate((n - 0.72) * 3.4) * saturate(dir.y * 3.0);
                sky = lerp(sky, _Cloud.rgb, cloud * 0.85);

                float3 sun = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(dir, sun));
                sky += pow(sunDot, 180.0) * fixed3(1.0, 0.95, 0.8) * 2.4;
                sky += pow(sunDot, 8.0) * fixed3(1.0, 0.85, 0.55) * 0.28;
                return fixed4(sky, 1);
            }
            ENDCG
        }
    }
}
