Shader "Populous/Follower Selection"
{
    Properties
    {
        [HideInInspector] _Mood ("Selection style", Float) = 0
        [HideInInspector] _SelectionCenter ("Follower position", Vector) = (0,0,0,0)
        [HideInInspector] _SelectionGroundNormal ("Ground normal", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mood;
                float4 _SelectionCenter;
                float4 _SelectionGroundNormal;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float2 offset : TEXCOORD0; float2 cue : TEXCOORD1; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(position);
                output.offset = world.xz - _SelectionCenter.xy;
                output.cue = float2(0, 1);
                if (uv.x != 0)
                {
                    float3 torso = _SelectionCenter.xzy;
                    float facing = dot(_SelectionGroundNormal.xyz, GetWorldSpaceNormalizeViewDir(torso));
                    float fade = 1 - smoothstep(.05, .25, facing);
                    float2 offset = uv * float2(.388, .10);
                    float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                    float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                    world = torso + right * offset.x + up * offset.y;
                    output.offset = offset;
                    output.cue = float2(1, fade);
                }
                output.position = TransformWorldToHClip(world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = abs(input.offset);
                if (_Mood>.5)
                {
                    if(input.cue.x>.5)discard;
                    float r=length(p);
                    float stroke=abs(r-.257);
                    float w=clamp(fwidth(r)*.69,.006,.063);
                    float rim=1-smoothstep(.012-w,.012+w,stroke);
                    float range=1-smoothstep(.031-w,.031+w,stroke);
                    float light=_Mood>1.5?1:.72;
                    half3 gold=lerp(half3(.13,.08,.062),half3(1,.785,.308)+light*.146,saturate(rim*1.58));
                    half opacity=saturate(.87*range+(.055+(.105*light))*(1-smoothstep(.22,.27,r)));
                    #ifndef UNITY_COLORSPACE_GAMMA
                        gold=SRGBToLinear(gold);
                    #endif
                    return half4(gold,opacity);
                }
                float stroke, width, outer;
                if (input.cue.x > .5)
                {
                    // Two small inward-pointing ticks flank the visible figure on an away-facing bank.
                    p -= float2(.257, 0);
                    const float2 arm = float2(.065, .048);
                    stroke = length(p - arm * saturate(dot(p, arm) / dot(arm, arm)));
                    width = .014;
                    outer = .030;
                }
                else
                {
                    // Reflect one round-ended arc into each quadrant. The open axes leave the ground visible.
                    p = float2(max(p.x, p.y), min(p.x, p.y));
                    const float radius = .415;
                    const float2 cap = radius * float2(.978148, .207912);
                    stroke = p.y * cap.x < p.x * cap.y ? length(p - cap) : abs(length(p) - radius);
                    width = .028;
                    outer = .046;
                }
                float aa = clamp(.5 * fwidth(stroke), .001, .039);
                half core = 1 - smoothstep(width - aa, width + aa, stroke);
                half opacity = 1 - smoothstep(outer - aa, outer + aa, stroke);
                half3 colour = lerp(half3(.045, .17, .15), half3(.73, .99, .84), core);
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = SRGBToLinear(colour);
                #endif
                return half4(colour, opacity * input.cue.y);
            }
            ENDHLSL
        }
    }
}
