// Soft additive glow, drawn on top of an object's normal material.
// Works in both URP and the Built-in Render Pipeline.
Shader "Custom/SoftGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (1.0, 0.65, 0.3, 1)
        _BaseGlow ("Overall Glow", Range(0, 1)) = 0.06
        _RimStrength ("Edge Glow", Range(0, 3)) = 0.6
        _RimPower ("Edge Tightness", Range(0.5, 8)) = 3
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 1.5
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Blend One One       // add light, never darken
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1       // avoid flicker against the base material

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _GlowColor;
            half _BaseGlow, _RimStrength, _RimPower;
            half _PulseSpeed, _PulseAmount;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.positionWS = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);

                // Bright where the surface turns away from the camera
                half rim = pow(1.0 - saturate(dot(n, viewDir)), _RimPower);

                // Gentle breathing between (1 - _PulseAmount) and 1
                half wave = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed);
                half pulse = lerp(1.0 - _PulseAmount, 1.0, wave);

                half glow = (_BaseGlow + rim * _RimStrength) * pulse;
                half4 col = half4(_GlowColor.rgb * glow, 0);

                // Fade to black in fog, because this pass is additive
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, half4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
}
