Shader "Debug/DrillBit_Volume"
{
    Properties
    {
        _MainColor ("Drill Color", Color) = (0, 1, 0, 0.5)
        _VolumeTex ("3D Texture", 3D) = "" {}
        _Threshold ("Alpha Threshold", Range(0, 1)) = 0.5
        _StepSize ("Step Size", Float) = 0.01
        _Iterations ("Max Iterations", Int) = 100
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

            sampler3D _VolumeTex;
            float4 _MainColor;
            float _Threshold;
            float _StepSize;
            int _Iterations;

            v2f vert (appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // We keep localPos to define the ray direction
                o.localPos = v.vertex.xyz;
                o.localCamPos = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                // 1. Setup Ray
                float3 ro = i.localCamPos;
                // Direction from Camera to the specific pixel on the mesh surface
                float3 rd = normalize(i.localPos - i.localCamPos);
    
                // 2. Start at the mesh surface, not the camera
                // This prevents the ray from having to travel through empty space 
                // from the camera to the object.
                float3 p = i.localPos; 
    
                [loop]
                for (int step = 0; step < _Iterations && step < 256; step++) {
                    // 3. Map local pos (-0.5 to 0.5) to Texture UVW (0 to 1)
                    float3 uvw = p + 0.5;

                    // 4. Hard Boundary Check
                    if (any(uvw < 0) || any(uvw > 1)) {
                        break; 
                    }

                    // 5. Sample
                    float val = 1.0 - tex3D(_VolumeTex, uvw).r;

                    if (val > _Threshold) {
                        // Success! Return color
                        return _MainColor; 
                    }

                    // 6. Advance the ray
                    p += rd * _StepSize;
                }
    
                discard;
                return 0;
            }
            ENDCG
        }
    }
}