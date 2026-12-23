Shader "Populous/Settlement Timber"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../../Resources/Sunlight.hlsl"

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 grain : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.grain = uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.grain.xy;
                float seed = i.grain.w;
                half3 colour;
                if (i.grain.z < 0)
                {
                    float r = length(uv - float2(.09 * seed, -.06));
                    float ring = r * (3.25 + seed * 1.13) + .104 * sin(uv.x * 6 + r * 3);
                    float contrast = saturate(1 - 1.5 * fwidth(ring));
                    float grain = .5 + .5 * contrast * sin(TWO_PI * ring);
                    colour = lerp(half3(.727,.483,.252), half3(.984,.782,.459), grain);
                    float d=length(uv);
                    colour+=half3(.12,.083,.042)*smoothstep(.55,.75,d);
                    colour=lerp(colour,half3(.285,.12,.068),smoothstep(.74,.88,d));
                    float split=abs(uv.y+uv.x*(seed-.4)*1.94);
                    colour*=1-.53*(1-smoothstep(.006,.02+max(fwidth(split),.009),split))*
                        smoothstep(.08,.53,uv.x);
                }
                else
                {
                    float wobble=sin(uv.x*7+uv.y*25.13274+seed*8);
                    float knot=sin(uv.y*31.4159-seed*9+uv.x*18);
                    float ridge = uv.y * 13 + .261*wobble + .084*knot + seed;
                    float contrast = saturate(1 - 1.5 * fwidth(ridge));
                    float bark = .5 + .5 * contrast * sin(TWO_PI * ridge);
                    float bed=.5+.5*sin(uv.y*25.13274+.6*wobble+4.19*seed);
                    float grooves=contrast*(1-smoothstep(.06,.27,bark));
                    colour=lerp(half3(.249,.126,.078),half3(.596,.323,.156),
                        saturate(.285*bark+.33*bed+.315*seed+.17-.19*grooves));
                    colour+=half3(.112,.09,.053)*smoothstep(.835,.976,knot)*bed*contrast;
                    colour+=half3(.283,.176,.106)*smoothstep(.473,.498,abs(uv.x-.5));
                    if (i.grain.z > .5)
                    {
                        float fromCord = min(abs(uv.x - .21), abs(uv.x - .79));
                        float aa = max(.5 * fwidth(uv.x), .001);
                        float cord = 1 - smoothstep(.018 - aa, .018 + aa, fromCord);
                        colour = lerp(colour, half3(.84,.70,.46), cord);
                    }
                }
                half3 n=normalize(i.normal);
                half sun = smoothstep(-.39,.83,dot(n,_MainLightPosition.xyz));
                half shade = 1;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                shade = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world)),
                             1, GetMainLightShadowFade(i.world));
                #endif
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                half rim=pow(1-saturate(dot(n,eye)),3)*saturate(.7+n.y);
                half3 ambient=half3(.522,.548,.671)+.113*n.y;
                half3 lit=colour*(ambient+half3(.687,.619,.48)*sun*shade)+rim*half3(.163,.109,.061);
                lit=lit*Daylight(i.world,i.pos)+ReflectedFire(i.world,n,colour);
                #ifndef UNITY_COLORSPACE_GAMMA
                lit=SRGBToLinear(lit);
                #endif
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 VertShadow(float3 pos : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(pos);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - world);
                #else
                float3 direction = _LightDirection;
                #endif
                float3 shadow = ApplyShadowBias(world, TransformObjectToWorldNormal(normal), direction);
                return ApplyShadowClamping(TransformWorldToHClip(shadow));
            }
            half4 FragShadow() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
