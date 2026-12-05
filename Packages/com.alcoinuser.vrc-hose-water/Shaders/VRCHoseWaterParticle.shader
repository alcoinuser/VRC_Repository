Shader "VRCHoseWater/RealisticWaterParticle"
{
    Properties
    {
        [Header(Textures and Colors)]
        _MainTex ("Water Texture (RGBA)", 2D) = "white" {}
        _WaterTint ("Water Body Tint", Color) = (0.76, 0.93, 1.0, 1.0)
        _FoamTint ("Foam & Rim Tint", Color) = (0.97, 0.99, 1.0, 1.0)
        _SpecularTint ("Specular Shine Tint", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Water Appearance)]
        _Opacity ("Overall Opacity", Range(0.0, 2.5)) = 1.0
        _BodyStrength ("Water Body Strength", Range(0.0, 2.0)) = 0.95
        _FoamStrength ("Foam / Splash Visibility", Range(0.0, 2.5)) = 1.10
        _SpecularStrength ("Specular Sparkle (Additive)", Range(0.0, 3.0)) = 0.85

        [Header(Flow Animation for Seamless Trail)]
        _UVScroll ("UV Scroll Speed (X, Y)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _WaveDistort ("Micro Wobble (Amp, Freq, Speed, 0)", Vector) = (0.0, 0.0, 0.0, 0.0)

        [Header(World Lighting Integration)]
        _LightingInfluence ("World Light Influence", Range(0.0, 1.0)) = 0.65
        _MinAmbient ("Min Brightness (Dark Worlds)", Range(0.05, 1.0)) = 0.35
        _MaxLight ("Max Brightness Clamp", Range(0.8, 3.0)) = 1.65

        [Header(Depth and Soft Particles)]
        [Toggle] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticles ("Soft Particle Fade Factor", Range(0.1, 6.0)) = 1.5
        _CameraOffset ("Camera Pull Offset (Prevents Z-Fighting)", Range(0.0, 0.08)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        // Premultiplied Alpha: transparent clear body + crisp white foam + additive-like specular sparkle
        Blend One OneMinusSrcAlpha
        ColorMask RGB
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_particles
            #pragma multi_compile_fog

            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            fixed4 _WaterTint;
            fixed4 _FoamTint;
            fixed4 _SpecularTint;

            half _Opacity;
            half _BodyStrength;
            half _FoamStrength;
            half _SpecularStrength;

            float4 _UVScroll;
            float4 _WaveDistort;

            half _LightingInfluence;
            half _MinAmbient;
            half _MaxLight;

            half _UseSoftParticles;
            half _SoftParticles;
            float _CameraOffset;

            fixed4 _LightColor0;

            #ifdef SOFTPARTICLES_ON
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                #ifdef SOFTPARTICLES_ON
                float4 projPos : TEXCOORD2;
                #endif
                half3 lighting : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 ComputeWaterLighting()
            {
                half3 shUp = ShadeSH9(half4(0.0h, 1.0h, 0.0h, 1.0h));
                half3 shSide = ShadeSH9(half4(0.0h, 0.25h, 0.968h, 1.0h));
                half3 ambient = max(half3(0.0h, 0.0h, 0.0h), shUp * 0.65h + shSide * 0.35h);

                // Soft omnidirectional scatter approximation for clear/foamy water droplets
                half3 dirLight = max(half3(0.0h, 0.0h, 0.0h), _LightColor0.rgb) * 0.65h;
                half3 worldLight = ambient + dirLight;

                half lum = dot(worldLight, half3(0.299h, 0.587h, 0.114h));
                if (lum < _MinAmbient)
                {
                    worldLight = (lum > 0.001h)
                        ? worldLight * (_MinAmbient / lum)
                        : half3(_MinAmbient, _MinAmbient, _MinAmbient);
                }
                else if (lum > _MaxLight)
                {
                    worldLight *= (_MaxLight / lum);
                }

                return lerp(half3(1.0h, 1.0h, 1.0h), worldLight, _LightingInfluence);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;

                // Optional slight pull toward camera (keeps impact ripples cleanly above floors/walls)
                if (_CameraOffset > 0.0001)
                {
                    float3 diff = _WorldSpaceCameraPos.xyz - worldPos;
                    float dist = length(diff);
                    if (dist > 0.001)
                    {
                        worldPos += (diff / dist) * _CameraOffset;
                    }
                }

                o.vertex = UnityWorldToClipPos(worldPos);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color;
                o.lighting = ComputeWaterLighting();

                #ifdef SOFTPARTICLES_ON
                o.projPos = ComputeScreenPos(o.vertex);
                COMPUTE_EYEDEPTH(o.projPos.z);
                #endif

                UNITY_TRANSFER_FOG(o, o.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uv;

                // Optional UV scroll & micro flow wobble (used on seamless trail ribbon)
                if (abs(_UVScroll.x) + abs(_UVScroll.y) > 0.0001)
                {
                    uv += _UVScroll.xy * _Time.y;
                }
                if (_WaveDistort.x > 0.0001)
                {
                    uv.y += sin(uv.x * _WaveDistort.y + _Time.y * _WaveDistort.z) * _WaveDistort.x;
                }

                fixed4 tex = tex2D(_MainTex, uv);

                // Soft particles depth fade (only when enabled on material and depth buffer is valid)
                half softFade = 1.0h;
                #ifdef SOFTPARTICLES_ON
                if (_UseSoftParticles > 0.5h)
                {
                    float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos));
                    // Guard against cameras that do not render a depth texture
                    #if defined(UNITY_REVERSED_Z)
                    bool hasDepth = rawDepth > 0.00001;
                    #else
                    bool hasDepth = rawDepth < 0.99999 && rawDepth > 0.00001;
                    #endif
                    if (hasDepth)
                    {
                        float sceneZ = LinearEyeDepth(rawDepth);
                        float partZ = i.projPos.z;
                        softFade = saturate(_SoftParticles * (sceneZ - partZ));
                    }
                }
                #endif

                // Decode grayscale water shape (neutral so ANY tint color renders cleanly without blue bias)
                half bodyMask = max(tex.r, max(tex.g, tex.b));
                half waterChroma = saturate((tex.b - tex.r) * 2.2h);
                half foamMask = smoothstep(0.46h, 0.88h, tex.r);
                half specMask = smoothstep(0.76h, 0.99h, tex.r);

                half3 bodyCol = bodyMask * _WaterTint.rgb * _BodyStrength;
                half3 foamCol = _FoamTint.rgb * foamMask * _FoamStrength * 0.52h;
                half3 specCol = _SpecularTint.rgb * specMask * _SpecularStrength;

                half3 litBase = (bodyCol + foamCol) * i.lighting;
                half3 litSpec = specCol * max(i.lighting, half3(0.65h, 0.65h, 0.65h));

                half alpha = saturate(tex.a * i.color.a * _Opacity * softFade);

                // Premultiplied Alpha output (scales naturally from crystal-clear water to milky/opaque liquids)
                half opaqueBoost = saturate((_Opacity - 1.0h) * 0.65h);
                half3 finalRGB = (litBase * i.color.rgb) * alpha
                               + (litSpec * i.color.rgb) * saturate(alpha * 1.45h);
                half finalA = saturate(alpha * lerp(1.0h - 0.16h * waterChroma, 1.0h, opaqueBoost) + specMask * alpha * 0.22h);

                fixed4 col = fixed4(finalRGB, finalA);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }

    Fallback "Particles/Standard Unlit"
}
