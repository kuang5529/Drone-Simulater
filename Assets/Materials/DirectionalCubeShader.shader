Shader "Custom/DirectionalCubeShader"
{
    Properties
    {
        _ColorFront ("Front Color", Color) = (1,1,1,1)
        _ColorBack ("Back Color", Color) = (1,1,1,1)
        _ColorLeft ("Left Color", Color) = (1,1,1,1)
        _ColorRight ("Right Color", Color) = (1,1,1,1)
        _ColorTop ("Top Color", Color) = (1,1,1,1)
        _ColorBottom ("Bottom Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            float4 _ColorFront;
            float4 _ColorBack;
            float4 _ColorLeft;
            float4 _ColorRight;
            float4 _ColorTop;
            float4 _ColorBottom;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = normalize(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = i.normal;

                if (n.z > 0.5) return _ColorFront;
                if (n.z < -0.5) return _ColorBack;
                if (n.x > 0.5) return _ColorRight;
                if (n.x < -0.5) return _ColorLeft;
                if (n.y > 0.5) return _ColorTop;
                if (n.y < -0.5) return _ColorBottom;

                return float4(1,1,1,1);
            }
            ENDCG
        }
    }
}
