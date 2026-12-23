Shader "Hidden/Island/SunDye"
{
    Properties { _MainTex ("Portraits", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Dye
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float3 _Thread;

            float4 Dye(v2f_img input) : SV_Target
            {
                float4 raw=tex2D(_MainTex,input.uv);
                float3 c=LinearToGammaSpace(raw.rgb);
                // The woven bands and feathers have a blue base. Keep the
                // bronze, skin, deep navy shadows and the cool rim light.
                float fabric=smoothstep(.026,.111,c.b-max(c.r,c.g*.99));
                fabric*=smoothstep(.13,.33,c.b)*(1-smoothstep(.64,.9,c.g/max(.001,c.b)));
                float neutral=min(c.r,c.g);
                float3 woven=neutral+_Thread*max(0,c.b-neutral);
                woven+=max(0,c.g-neutral)*.155;
                float3 shaded=lerp(c,saturate(woven),fabric);
                return float4(GammaToLinearSpace(shaded),raw.a);
            }
            ENDCG
        }
    }
}
