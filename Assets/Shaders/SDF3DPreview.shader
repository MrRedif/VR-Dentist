Shader "Hidden/SDF3DPreview"
{
    Properties {
        _VolumeTex ("Volume Texture", 3D) = "white" {} // Ýsmi deðiþtirdik
        _Slice ("Slice", Float) = 0.5
        _Axis ("Axis", Int) = 0
    }
    SubShader {
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            
            sampler3D _VolumeTex; // Ýsmi deðiþtirdik
            float _Slice;
            int _Axis;

            v2f vert (appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                float3 samplingPos;
                if(_Axis == 0) samplingPos = float3(i.uv, _Slice);      
                else if(_Axis == 1) samplingPos = float3(i.uv.x, _Slice, i.uv.y); 
                else samplingPos = float3(_Slice, i.uv);                
                
                // _VolumeTex'den okuma yapýyoruz
                return tex3D(_VolumeTex, samplingPos);
            }
            ENDCG
        }
    }
}