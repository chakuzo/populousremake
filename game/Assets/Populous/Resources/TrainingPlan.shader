Shader "Populous/Training Plan"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            float _Modern;
            struct Output { float4 position : SV_POSITION; float3 tile : TEXCOORD0; float4 edges : TEXCOORD1; };
            Output vert(float4 position : POSITION, float3 tile : TEXCOORD0, float4 edges : TEXCOORD1)
            {
                Output o;
                o.position = TransformObjectToHClip(position.xyz);
                o.tile = tile;
                o.edges = edges;
                return o;
            }

            half4 EntranceArrow(float2 uv, half3 ink)
            {
                // +V points away from the door. Join the shaft and the head before outlining.
                float head = max(abs(uv.x - .5) * 1.15 + uv.y - .92, .45 - uv.y);
                float shaft = max(abs(uv.x - .5) - .115, max(.08 - uv.y, uv.y - .54));
                float edge = min(head, shaft);
                float pixels = edge / max(fwidth(edge), .001);
                half interior = 1 - smoothstep(-.65, .3, pixels);
                half opacity = 1 - smoothstep(.55, 1.45, pixels);
                return half4(lerp(ink, SRGBToLinear(half3(1, .96, .76)), interior), opacity);
            }

            half4 frag(Output input) : SV_Target
            {
                float2 uv = input.tile.xy;
                float2 footprint = max(fwidth(uv), .001);
                half3 ink = SRGBToLinear(half3(.08, .15, .16));
                if(_Modern>.5)
                {
                    if(input.tile.z>4.5 || (input.tile.z>1.5 && input.tile.z<2.5))return EntranceArrow(uv,ink);
                    bool bad=input.tile.z>3.5 || (input.tile.z>.5 && input.tile.z<1.5);
                    float2 ends=min(uv,1-uv)/footprint;
                    float4 e=float4(uv.x,1-uv.x,uv.y,1-uv.y);
                    float4 pixels=lerp(float4(1000,1000,1000,1000),e/footprint.xxyy,input.edges);
                    float stroke=min(min(pixels.x,pixels.y),min(pixels.z,pixels.w));
                    float grid=1-smoothstep(.16,.94,min(ends.x,ends.y));
                    half3 mark=bad?half3(1,.26,.16):half3(.71,1,.47);
                    #ifndef UNITY_COLORSPACE_GAMMA
                    mark=SRGBToLinear(mark);
                    #endif
                    return half4(mark,.2+.17*grid+.58*(1-smoothstep(1,2,stroke)));
                }
                if (input.tile.z>4.5)
                {
                    // The original ground arrow has a separate short tail and a soft edge.
                    float x=abs(uv.x-.5);
                    float head=max((x-(uv.y-.11)*.68)*.83,uv.y-.52);
                    float tail=(length(float2(x,(uv.y-.71)*.86))-.11);
                    float distance=min(head,tail);
                    half alpha=1-smoothstep(-.045,.085,distance);
                    return half4(1,1,1,.88*alpha);
                }
                if (input.tile.z>2.5)
                {
                    float4 margin=lerp(float4(1,1,1,1),float4(uv.x,1-uv.x,uv.y,1-uv.y),input.edges);
                    float2 toBorder=float2(min(margin.x,margin.y),min(margin.z,margin.w));
                    float corner=length(max(.66-toBorder,0));
                    half fade=smoothstep(0,.48,.66-corner);
                    bool rejected=input.tile.z>3.5;
                    return half4(rejected ? half3(1,0,0) : half3(1,1,1),fade*(rejected ? .55 : .26));
                }
                if (input.tile.z > 1.5)
                    return EntranceArrow(uv, ink);

                bool blocked = input.tile.z > .5;
                half3 accent = SRGBToLinear(blocked ? half3(1, .52, .41) : half3(.96, .86, .64));
                half3 wash = SRGBToLinear(blocked ? half3(.85, .18, .12) : half3(.76, .64, .41));
                half4 result = half4(wash, blocked ? .35 : .10);

                float2 toSide = min(uv, 1 - uv) / footprint;
                float edge = min(toSide.x, toSide.y);
                result = lerp(result, half4(ink, .88), 1 - smoothstep(1.05, 1.95, edge));
                result = lerp(result, half4(accent, .96), 1 - smoothstep(.3, 1.05, edge));

                if (blocked)
                {
                    float2 p = abs(uv - .5);
                    float diagonal = abs(p.x - p.y) / (footprint.x + footprint.y);
                    float2 ends = (p - .30) / footprint;
                    float mark = max(diagonal, max(ends.x, ends.y));
                    result = lerp(result, half4(ink, .98), 1 - smoothstep(1, 1.85, mark));
                    result = lerp(result, half4(accent, 1), 1 - smoothstep(.35, 1, mark));
                }
                return result;
            }
            ENDHLSL
        }
    }
}
