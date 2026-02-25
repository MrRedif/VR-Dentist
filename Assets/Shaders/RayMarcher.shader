Shader "Debug/DrillBit"
{
    Properties
    {
        _MainColor ("Drill Color", Color) = (0, 1, 0, 0.5)
        _Radius ("Sphere Radius", Float) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata {
                float4 vertex : POSITION;
            };

            struct v2f {
                float4 pos : SV_POSITION;
                float3 localPos : TEXCOORD0;
                float3 localCamPos : TEXCOORD1;
            };

            float _Radius;
            float4 _MainColor;

            // Simplified: SDF for a Sphere centered at local (0,0,0)
            float sdSphere(float3 p, float s) {
                return length(p) - s;
            }

            v2f vert (appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xyz;
                o.localCamPos = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                float3 ro = i.localCamPos;
                float3 rd = normalize(i.localPos - i.localCamPos);
                
                float t = 0;
                for (int step = 0; step < 80; step++) {
                    float3 p = ro + rd * t;
                    
                    // The distance to a sphere is just its length minus radius
                    float d = sdSphere(p, _Radius);
                    
                    if (d < 0.001) {
                        return _MainColor;
                    }
                    t += d;
                    if (t > 10.0) break;
                }
                
                discard;
                return 0;
            }
            ENDCG
        }
    }
}