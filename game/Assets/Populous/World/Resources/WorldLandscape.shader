Shader "Populous/World Landscape"
{
    Properties
    {
        _Solstice ("Sun court", 2D) = "white" {}
        _Eclipse ("Eclipse floor", 2D) = "white" {}
        _SunMeadow ("Island paint", 2D) = "white" {}
        _Hills ("Meadow and stone", 2D) = "black" {}
        _SunCoast ("Shore distance", 2D) = "white" {}
        _TerrainCells ("Terrain corners", 2D) = "black" {}
        _WaterWaves ("Ocean wave field", 2D) = "gray" {}
        _BridgeFootprint ("Planned bridge vertices", 2D) = "black" {}
        [HideInInspector] _PlanLight ("Local building plans", 2D) = "black" {}
        [HideInInspector] _HasPlans ("Has marked ground", Integer) = 0
        [HideInInspector] _FaultMask ("Damaged ground", 2D) = "black" {}
        [HideInInspector] _LavaTexture ("Lava animation", 2D) = "black" {}
        [HideInInspector] _HasFaults ("Has damaged ground", Integer) = 0
        [HideInInspector] _ShoreWashTime ("Breaking wave turn", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_TerrainCells);
            TEXTURE2D(_WaterWaves);
            TEXTURE2D(_BridgeFootprint);
            TEXTURE2D(_PlanLight);
            SAMPLER(sampler_PlanLight);
            TEXTURE2D(_LandFade);
            TEXTURE2D(_LandPalette);
            TEXTURE2D(_LandDisplacement);
            TEXTURE2D(_FaultMask);
            SAMPLER(sampler_FaultMask);
            TEXTURE2D(_LavaTexture);
            TEXTURE2D(_LandCorners);
            SAMPLER(sampler_LandCorners);
            SAMPLER(sampler_BridgeFootprint);
            CBUFFER_START(UnityPerMaterial)
            float4 _GroundStep;
            float4 _WorldFocus; // focus XZ, wrapped map width
            float4 _CastReach; // caster XZ, reach, wrapped map width
            float4 _CastAim;   // target XZ, target state (+1 available, -1 out of range), show bridge footprint
            float4 _Courts[8];
            float4 _FinalBattle; // centre, age in turns and turns until combat
            float4 _StrikeLights[4]; // impact XZ and fraction of its afterglow
            int _StrikeLightCount;
            float4 _BlastLight; // fireball XZ and ground illumination
            float _Curvature;
            float _WaveHeightScale;
            int _WaterTurn;
            int _HasFaults;
            int _HasPlans;
            float _WaterBlend;
            float _WaterTime;
            float _ShoreWashTime;
            CBUFFER_END

            int2 MapCell(int2 cell)
            {
                // Offset by half a cell to keep the quotient clear of roundoff on seams.
                return cell - int2(floor((float2(cell) + .5) / _WorldFocus.z) * _WorldFocus.z);
            }

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 grid : TEXCOORD0;
                half fog : TEXCOORD1;
                half light : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                // Unbent terrain normal and elevation, before waves or world curvature.
                float4 ground : TEXCOORD4;
                half raisedSoil : TEXCOORD5;
            };

            int Wave(int index)
            {
                return int(round(LOAD_TEXTURE2D(_WaterWaves, int2(index & 255, (index >> 8) & 255)).r * 255));
            }

            float2 WaveSample(int offset, int turn)
            {
                int value = Wave(offset + 257 * turn) + Wave(offset - 257 * turn + 76);
                return float2((value >> 3) * _WaveHeightScale, (16 + (value >> 4)) / 32.0);
            }

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 opening : TEXCOORD0,
                          float4 motion : TEXCOORD1)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position);
                o.ground = float4(TransformObjectToWorldNormal(normal), world.y);
                o.raisedSoil = (1.0 - smoothstep(0.01, 0.09, opening.x)) *
                               smoothstep(0.045, 0.18, world.y - opening.x);
                o.grid = world.xz + 0.5;
                int2 vertex = MapCell(int2(round(o.grid)));
                o.light = 1;
                if (LOAD_TEXTURE2D(_TerrainCells, vertex).a == 0)
                {
                    int offset = 16 * (256 * vertex.y + vertex.x);
                    float2 wave = lerp(WaveSample(offset, _WaterTurn),
                                       WaveSample(offset, (_WaterTurn + 1) & 255), _WaterBlend);
                    world.y = wave.x;
                    o.light = wave.y;
                }
                if(_GroundStep.y>0 && motion.w==_GroundStep.x && motion.w>0)
                {
                    float s=_GroundStep.y;
                    world.y=lerp(world.y,motion.x,s);
                    float3 oldN=normalize(float3(motion.y,1,motion.z));
                    o.ground.xyz=normalize(lerp(o.ground.xyz,oldN,s));
                    o.ground.w=lerp(o.ground.w,motion.x,s);
                }
                float2 fromFocus = world.xz - _WorldFocus.xy;
                // A centre belongs to both diagonals. It inherits the mean
                // bend of the endpoints on either side, including over a seam.
                world.y -= (dot(fromFocus, fromFocus)+opening.y*.5) * _Curvature;
                o.positionWS = world;
                o.pos = TransformWorldToHClip(world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 GroundNormal(Varyings i) : SV_Target
            {
                float2 bend=2*_Curvature*(i.positionWS.xz-_WorldFocus.xy);
                float3 n=i.ground.xyz;
                return half4(normalize(float3(n.x+bend.x*n.y,n.y,n.z+bend.y*n.y)),0);
            }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ POPULOUS_LAND_TABLES SUNCREST
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // The shoreline follows the bilinear corner altitudes independently of the mesh diagonal.
            float2 Corner(int2 cell)
            {
                float3 data = round(LOAD_TEXTURE2D(_TerrainCells, MapCell(cell)).rgb * 255);
                return float2(data.r + 256 * data.g, data.b);
            }

            float GroundNoise(float2 p, uint period, float footprint);

            int Displacement(int2 texel)
            {
                int raw = int(round(LOAD_TEXTURE2D(_LandDisplacement, texel & 255).r * 255));
                return raw >= 128 ? raw - 256 : raw;
            }

            // The full-resolution original rasterizes each cell to 64 indexed texels.
            // Displacement selects the altitude band. Its diagonal difference selects the light.
            half3 NativeGround(float2 grid, float altitude, float waveLight, float wet)
            {
                int2 texel = int2(floor(grid * 64.0));
                float2 corner = SAMPLE_TEXTURE2D(_LandCorners,sampler_LandCorners,(texel / 64.0 + .5)/_WorldFocus.z).rg * 255.0;
                int noise = Displacement(texel >> 1);
                int bump = Displacement((texel + 1) >> 1) - noise;
                int h = clamp((int)altitude,0,1022);
                int scale = clamp(3 * h - 64,320,1024);
                int row = clamp(h + ((scale * noise) >> 10),0,1151);
                int luma = clamp((int)corner.x + (bump >> 2),0,255);
                int index = int(round(LOAD_TEXTURE2D(_LandFade,int2(luma,row)).r * 255)) + ((int)corner.y >> 2) * 128;
                half3 rgb = LOAD_TEXTURE2D(_LandPalette,int2(index & 127,(index >> 7) & 63)).rgb;
                rgb *= lerp(1.0,clamp(waveLight,.72,1.25),wet);
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = SRGBToLinear(rgb);
                #endif
                return rgb;
            }

            float BreakingWave(float4 tags, float2 uv)
            {
                // Arrival times wrap independently. Blend their wave envelopes across the quad.
                float4 age = _ShoreWashTime - (tags - 1.0);
                age += 255.0 * (1.0 - step(0.0, age));
                float4 crest = step(.5, tags) * smoothstep(0.0, 1.6, age) * (1.0 - smoothstep(2.1, 8.0, age));
                return lerp(lerp(crest.x, crest.y, uv.x), lerp(crest.z, crest.w, uv.x), uv.y);
            }

            half3 WaterColour(Varyings i, float altitude, float pixelFootprint, float breakingWave)
            {
                // Whole cycles wrap at both the map seam and the 256-second water clock.
                float2 uv = i.grid * (TWO_PI / 128.0);
                float t = _WaterTime * (TWO_PI / 256.0);
                float drift = sin(dot(uv, float2(3, 7)) + 7.0 * t);
                float current = sin(dot(uv, float2(-5, 4)) - 9.0 * t);
                float swell = sin(dot(uv, float2(12, 19)) + 1.7 * drift + current - 23.0 * t);
                float crossing = sin(dot(uv, float2(-12, 5)) + 1.8 * current + drift + 18.0 * t);
                // Advect two uneven fields through each other. Their wrap is exactly 128 lattice cells.
                float travel = 0.5 * _WaterTime;
                float2 p = i.grid;
                float2 fetchUV = float2(2.0 * p.x - p.y, p.x + 2.0 * p.y) + float2(travel + drift, crossing);
                float fetch = GroundNoise(fetchUV, 128u, 2.3 * pixelFootprint);
                float2 gustUV = float2(5.0 * p.x + 2.0 * p.y, -2.0 * p.x + 6.0 * p.y)
                              + float2(swell + 1.6 * fetch, -travel);
                float gust = GroundNoise(gustUV, 128u, 6.4 * pixelFootprint);
                float ripple = sin(dot(uv, float2(30, 94)) + 3.2 * fetch + 1.5 * swell - 55.0 * t);
                float chop = sin(dot(uv, float2(-109, 161)) + 3.8 * gust - 1.7 * crossing - 89.0 * t);
                float rippleBand = 1.0 - smoothstep(0.17, 0.58, pixelFootprint);
                float chopBand = 1.0 - smoothstep(0.08, 0.29, pixelFootprint);
                float capillary = sin(dot(uv, float2(73, 729)) + 6.3 * fetch + 4.7 * gust + 1.3 * chop - 151.0 * t);
                float crossRipple = sin(dot(uv, float2(-389, 347)) - 5.5 * gust + 3.8 * fetch + 1.2 * ripple + 123.0 * t);
                float fineBand = 1.0 - smoothstep(0.035, 0.14, pixelFootprint);
                float wind = smoothstep(0.12, 0.83, fetch);
                float2 slope = float2(0.025 * swell - 0.022 * crossing, 0.031 * swell + 0.017 * crossing);
                slope += float2(0.024, 0.052) * ripple * rippleBand + float2(-0.035, 0.046) * chop * chopBand;
                slope += fineBand * (0.35 + 0.65 * wind) * (float2(0.013, 0.111) * capillary
                                                         + float2(-0.061, 0.056) * crossRipple);
                float2 bend = 2.0 * _Curvature * (i.positionWS.xz - _WorldFocus.xy);
                float3 normal = normalize(float3(slope.x + bend.x, 1.0, slope.y + bend.y));
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = saturate(dot(normal, view));
                float fresnel = pow(1.0 - facing, 3.0);
                float skyHeight = saturate(reflect(-view, normal).y);
                half3 sky = lerp(half3(0.66, 0.74, 0.72), half3(0.47, 0.65, 0.77), skyHeight);
                float shoreAltitude = altitude + (fetch - 0.5) * 18.0 + (gust - 0.5) * 6.0;
                float shoal = smoothstep(80.0, 158.0, shoreAltitude);
                half3 body = lerp(half3(0.095, 0.27, 0.36), half3(0.23, 0.42, 0.41), shoal);
                body *= 1.0 + 0.016 * swell + 0.065 * (fetch - 0.5) + 0.045 * (i.light - 1.0);
                half3 colour = lerp(body, sky, 0.08 + 0.48 * fresnel);

                float3 halfDir = normalize(view + _MainLightPosition.xyz);
                float glint = pow(saturate(dot(normal, halfDir)), 76.0);
                float crest = fineBand * wind * smoothstep(0.46, 1.04, 0.65 * capillary + 0.46 * crossRipple)
                            * smoothstep(0.26, 0.78, gust);
                colour = lerp(colour, half3(0.89, 0.90, 0.78), 0.34 * glint + 0.19 * crest);
                // Broken wash follows the shallows as the beach moves during a terrain edit.
                float wash = sin(0.09 * shoreAltitude + 1.5 * crossing + 2.9 * fetch - 29.0 * t);
                float foam = smoothstep(103.0, 143.0, shoreAltitude) * smoothstep(0.23, 0.95, wash)
                           * smoothstep(0.30, 0.84, 0.56 * fetch + 0.44 * gust + 0.15 * chop * chopBand);
                colour = lerp(colour, half3(0.74, 0.82, 0.75), 0.32 * foam);
                if (breakingWave > 0)
                {
                    // The same filtered ripples break up the advancing lip and leave thinner
                    // streaks behind it. Neighbouring wave arrivals share a single water surface.
                    float turbulence = .64 * fetch + .36 * gust;
                    float front = smoothstep(.29, .77, breakingWave + .37 * (turbulence - .5));
                    float lace = smoothstep(.29, .72, turbulence + .075 * chop * chopBand);
                    float washOpacity = .54 * front * lace + .085 * breakingWave;
                    colour = lerp(colour, half3(.78, .87, .81), washOpacity);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = SRGBToLinear(colour);
                #endif
                return colour;
            }

            // Periodic value noise. The four lanes hash the corners of one lattice square.
            // Blend toward the mean as the lattice becomes smaller than a screen pixel.
            float GroundNoise(float2 p, uint period, float footprint)
            {
                int2 cell = int2(floor(p));
                uint4 x = uint4(cell.x, cell.x + 1, cell.x, cell.x + 1) & (period - 1u);
                uint4 y = uint4(cell.y, cell.y, cell.y + 1, cell.y + 1) & (period - 1u);
                uint4 h = x * 0x9e3779b9u + y * 0x85ebca6bu + 0x68bc21ebu;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                float4 value = float4(h >> 8) * (1.0 / 16777216.0);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float noise = lerp(lerp(value.x, value.y, f.x), lerp(value.z, value.w, f.x), f.y);
                return lerp(noise, 0.5, smoothstep(0.42, 1.3, footprint));
            }

            // Rock breaks into uneven plates. Their joints fade before they become subpixel.
            float RockPlate(float2 p, float footprint, float patch)
            {
                int2 base = int2(floor(p));
                float2 local = frac(p);
                float nearest = 8, second = 8, tone = 0.5;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    int2 cell = (base + int2(x, z)) & 31;
                    uint h = (uint)cell.x * 0x9e3779b9u + (uint)cell.y * 0x85ebca6bu + 0xd1b54a35u;
                    h ^= h >> 16;
                    h *= 0x7feb352du;
                    h ^= h >> 15;
                    float2 seed = float2(h & 255u, (h >> 8) & 255u) / 255.0;
                    float2 d = float2(x, z) + 0.16 + 0.68 * seed - local;
                    float d2 = dot(d, d);
                    second = min(second, max(nearest, d2));
                    if (d2 < nearest) { nearest = d2; tone = seed.x; }
                }
                float joint = 1.0 - smoothstep(0.012, 0.055 + 0.25 * footprint, second - nearest);
                float structure = (tone - 0.5) * 0.22 - joint * (0.06 + 0.15 * patch);
                return 1.0 + structure * (1.0 - smoothstep(0.05, 0.42, footprint));
            }

            half3 GroundColour(Varyings i, float pixelFootprint, float broad, float patch)
            {
                float2 p = i.grid;
                float2 tuftUV = float2(3.0 * p.x + p.y, 4.0 * p.y - p.x);
                float tuft = GroundNoise(tuftUV + patch, 128u, pixelFootprint * 4.2);
                float2 grainUV = float2(8.0 * p.x - 2.0 * p.y, 3.0 * p.x + 6.0 * p.y);
                float grain = GroundNoise(grainUV + 1.6 * tuft, 128u, pixelFootprint * 8.5);

                float3 n = normalize(i.ground.xyz);
                float slope = length(n.xz) / max(n.y, 0.1);
                float elevation = i.ground.w;
                float variation = (broad - 0.5) * 0.16 + (patch - 0.5) * 0.10;
                float grassCover = smoothstep(0.10, 0.30, elevation + variation + (tuft - 0.5) * 0.04);
                float exposure = smoothstep(0.20, 0.54, slope + variation);

                float dry = smoothstep(0.015, 0.18, elevation + (patch - 0.5) * 0.06);
                half3 sand = lerp(half3(0.41, 0.43, 0.37), half3(0.72, 0.64, 0.47), dry);
                sand *= 0.93 + 0.14 * patch + 0.14 * (tuft - 0.5) + 0.17 * (grain - 0.5);
                half3 heath = lerp(half3(0.28, 0.39, 0.22), half3(0.54, 0.55, 0.32),
                                   saturate(0.58 * broad + 0.42 * patch + 0.34 * (tuft - 0.5)));
                heath *= 0.89 + 0.22 * tuft + 0.19 * (grain - 0.5);
                half3 colour = lerp(sand, heath, grassCover);
                if (exposure > 0)
                {
                    half3 rock = lerp(half3(0.34, 0.36, 0.35), half3(0.61, 0.58, 0.48),
                                      saturate(0.38 * broad + 0.62 * patch + 0.34 * (grain - 0.5)));
                    float2 plateUV = float2(0.5 * p.x + 0.25 * p.y, 0.25 * p.x - 0.5 * p.y + 3.0 * elevation);
                    rock *= RockPlate(plateUV + float2(patch, broad) * 0.46, pixelFootprint * (0.6 + 3.0 * slope), patch);
                    colour = lerp(colour, rock, exposure);
                }
                // Earthed-in sea bed stays bare, even after a raised causeway clears the grass line.
                half3 earth = lerp(half3(0.47, 0.39, 0.29), half3(0.65, 0.55, 0.39),
                                   saturate(0.45 * dry + 0.55 * patch + 0.32 * (tuft - 0.5)));
                colour = lerp(colour, earth * (0.93 + 0.14 * grain), i.raisedSoil);
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = SRGBToLinear(colour);
                #endif
                // Lighting follows the displayed, curved hillside. Material coverage stays anchored
                // to the underlying terrain, so panning the camera cannot turn a meadow into rock.
                float2 bend = 2.0 * _Curvature * (i.positionWS.xz - _WorldFocus.xy);
                float3 litNormal = normalize(float3(n.x + n.y * bend.x, n.y, n.z + n.y * bend.y));
                half sun = saturate(dot(litNormal, _MainLightPosition.xyz));
                return colour * (0.58h + 0.57h * sun);
            }

            float2 WrappedOffset(float2 worldXZ, float2 center)
            {
                float2 delta = worldXZ - center;
                return delta - _WorldFocus.z * round(delta / _WorldFocus.z);
            }

            half3 LightningGlow(half3 surface, float2 worldXZ, float3 normal, half wet)
            {
                half illumination = 0;
                for (int i = 0; i < _StrikeLightCount; ++i)
                {
                    float4 strike = _StrikeLights[i];
                    float2 offset = WrappedOffset(worldXZ, strike.xy);
                    float distance2 = dot(offset, offset);
                    if (distance2 >= 16.0) continue;
                    float envelope = 1.0 - strike.z;
                    float falloff = saturate(1.0 - distance2 / 16.0);
                    // Light scatters beneath the bolt. Ground facing it catches more light.
                    float3 incident = normalize(float3(-offset.x, 1.65, -offset.y));
                    half facing = saturate(dot(normal, incident));
                    half energy = envelope * envelope * falloff * falloff;
                    illumination = max(illumination, energy * lerp(0.46h + 0.54h * facing, 1.08h, wet));
                }
                return surface + illumination * half3(0.28h, 0.37h, 0.54h) * (0.72h + 0.28h * surface);
            }

            half3 DrawCastLine(half3 background, half3 ink, float distanceToLine, float pixelWidth)
            {
                float d = abs(distanceToLine) / max(pixelWidth, 0.015);
                half outline = 1.0 - smoothstep(1.0, 2.0, d);
                half core = 1.0 - smoothstep(0.35, 1.15, d);
                background = lerp(background, half3(0.018, 0.044, 0.052), outline * 0.78);
                return lerp(background, ink, core * 0.94);
            }

            half3 CastGuide(half3 colour, float2 worldXZ, float2 grid)
            {
                half3 mint = half3(0.49, 0.91, 0.76);
                if (_CastAim.w > 0)
                {
                    float coverage = SAMPLE_TEXTURE2D(_BridgeFootprint, sampler_BridgeFootprint,
                                                      (grid + 0.5) / _CastReach.w).r;
                    float aa = max(fwidth(coverage), 0.015);
                    float inside = smoothstep(0.5 - aa, 0.5 + aa, coverage);
                    colour = lerp(colour, half3(0.10, 0.60, 0.52), 0.20 * inside);
                    half3 rim = DrawCastLine(colour, half3(0.30, 0.87, 0.74), coverage - 0.5, aa);
                    colour = lerp(colour, rim, 0.76);
                }
                float edge = length(WrappedOffset(worldXZ, _CastReach.xy)) - _CastReach.z;
                colour = DrawCastLine(colour, mint, edge, fwidth(edge));
                if (_CastAim.z != 0)
                {
                    float2 p = WrappedOffset(worldXZ, _CastAim.xy);
                    float distanceToLine = length(p) - 0.36;
                    half3 ink = mint;
                    if (_CastAim.z < 0)
                    {
                        // Two short strokes form an X on the aimed ground.
                        float2 diagonal = abs(float2(p.x + p.y, p.x - p.y)) * 0.707107;
                        distanceToLine = length(float2(min(diagonal.x, diagonal.y),
                                                       max(0, max(diagonal.x, diagonal.y) - 0.38)));
                        ink = half3(1.0, 0.53, 0.17);
                    }
                    colour = DrawCastLine(colour, ink, distanceToLine, fwidth(distanceToLine));
                }
                return colour;
            }

            #ifdef SUNCREST
                #include "../../Resources/Sunlight.hlsl"
                #include "SunMeadow.hlsl"
                #include "SunAim.hlsl"
            #endif

            half4 Frag(Varyings i) : SV_Target
            {
                int2 cell = int2(floor(i.grid));
                float2 uv = frac(i.grid);
                float2 sw = Corner(cell), se = Corner(cell + int2(1, 0));
                float2 nw = Corner(cell + int2(0, 1)), ne = Corner(cell + int2(1, 1));
                float near = lerp(sw.x, se.x, uv.x);
                float far = lerp(nw.x, ne.x, uv.x);
                float altitude = lerp(near, far, uv.y);
                float2 pixelWidth = fwidth(i.grid);
                float pixelFootprint = length(pixelWidth);
                float broad = 0.5, patch = 0.5, wet = 1.0;
                if (altitude > 103)
                {
                    // Each domain advances a whole number of periods across the wrapped island.
                    broad = GroundNoise(i.grid * 0.25, 32u, pixelFootprint * 0.25);
                    float2 patchUV = float2(i.grid.x + i.grid.y, i.grid.y - i.grid.x) * 0.5;
                    patch = GroundNoise(patchUV + broad * 1.7, 64u, pixelFootprint * 0.8);
                    wet = 1.0 - smoothstep(110.0, 158.0, altitude + (patch - 0.5) * 12.0);
                }
                half3 colour = 0;
                #ifdef SUNCREST
                float breakage = _ShoreWashTime < 0 ? 0 : BreakingWave(float4(sw.y,se.y,nw.y,ne.y),uv);
                colour = PaintCoast(i, pixelFootprint, breakage, wet);
                #elif defined(POPULOUS_LAND_TABLES)
                float2 texelUV = floor(uv * 64.0) / 64.0;
                float band = lerp(lerp(sw.x,se.x,texelUV.x),lerp(nw.x,ne.x,texelUV.x),texelUV.y);
                colour = NativeGround(i.grid,band,i.light,wet);
                #else
                if (wet > 0)
                {
                    float wave = 0;
                    if (_ShoreWashTime >= 0)
                        wave = BreakingWave(float4(sw.y, se.y, nw.y, ne.y), uv);
                    colour = WaterColour(i, altitude, pixelFootprint, wave);
                }
                if (wet < 1)
                    colour = lerp(GroundColour(i, pixelFootprint, broad, patch), colour, wet);
                #endif
                if (_HasPlans != 0)
                {
                    half marked = SAMPLE_TEXTURE2D(_PlanLight, sampler_PlanLight, i.grid / _WorldFocus.z).r;
                    // A marked site brightens the ground grain. The original ramp
                    // extends between the centres of the marked and unmarked cells.
                    half3 lift = half3(.18, .21, .22) * marked;
                    #ifdef UNITY_COLORSPACE_GAMMA
                    colour = saturate(colour + lift);
                    #else
                    colour = SRGBToLinear(saturate(LinearToSRGB(colour) + lift));
                    #endif
                }
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
                half occlusion = (1.0h - shadow) * (1.0h - GetMainLightShadowFade(i.positionWS));
                #if defined(SUNCREST)
                    colour *= lerp(1.0h,half3(.344h,.429h,.588h),occlusion);
                #else
                    colour *= 1.0h - 0.48h * occlusion;
                #endif
                #endif
                #if !defined(SUNCREST)
                if (_StrikeLightCount > 0)
                    colour = LightningGlow(colour, i.positionWS.xz, normalize(i.ground.xyz), wet);
                if (_BlastLight.z > 0 && wet < 1)
                {
                    float2 delta = WrappedOffset(i.positionWS.xz, _BlastLight.xy);
                    // Enhanced lifts the three displayed colour channels together. At full
                    // strength the ridge gains about 42 palette levels at the target.
                    half lift = max(0.0h, (42.0h * _BlastLight.z - 4.5h * dot(delta,delta)) / 255.0h) * (1.0h - wet);
                    #ifdef UNITY_COLORSPACE_GAMMA
                    colour = saturate(colour + lift);
                    #else
                    colour = SRGBToLinear(saturate(LinearToSRGB(colour) + lift));
                    #endif
                }
                #endif
                #ifndef SUNCREST
                if (_HasFaults != 0)
                {
                    float heat = SAMPLE_TEXTURE2D(_FaultMask,sampler_FaultMask,i.grid / _WorldFocus.z).r;
                    if (heat > .01)
                    {
                        int2 pixel = int2(floor(i.grid*32)) & 63;
                        int frame = (_WaterTurn >> 1) & 31;
                        half3 lava = LOAD_TEXTURE2D(_LavaTexture,int2(pixel.x,pixel.y+64*frame)).rgb;
                        colour = lerp(colour,lava,smoothstep(.12,.86,heat));
                    }
                }
                #endif
                colour = MixFog(colour, i.fog);
                if (_CastReach.z > 0)
                {
                    #if defined(SUNCREST)
                        colour = SpellArea(colour, i.positionWS.xz, i.grid);
                    #else
                        colour = CastGuide(colour, i.positionWS.xz, i.grid);
                    #endif
                }
                return half4(colour, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment GroundNormal
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment GroundNormal
            ENDHLSL
        }
    }
}
