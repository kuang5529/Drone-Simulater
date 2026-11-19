Shader "Drone/AR/OcclusionAwareRing"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _OccludedAlpha ("Occluded opacity", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        CGINCLUDE
        #include "UnityCG.cginc"
        fixed4 _Color;
        half _OccludedAlpha;
        struct appdata { float4 vertex : POSITION; };
        struct v2f { float4 vertex : SV_POSITION; };
        v2f vert(appdata v) { v2f o; o.vertex = UnityObjectToClipPos(v.vertex); return o; }
        fixed4 fragVisible(v2f i) : SV_Target { return _Color; }
        fixed4 fragOccluded(v2f i) : SV_Target
        {
            fixed4 c = _Color;
            c.a *= _OccludedAlpha;
            return c;
        }
        ENDCG

        // Only the parts behind opaque scene geometry are faded.
        Pass
        {
            Name "Occluded"
            ZTest Greater
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragOccluded
            ENDCG
        }
        Pass
        {
            Name "Visible"
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragVisible
            ENDCG
        }
    }
}
