Shader "EvacAI/Campus"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct InputData {
                float4 pos : POSITION;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutputData {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float3 world : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            OutputData vert(InputData v) {
                OutputData o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(OutputData,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.pos);
                o.world=mul(unity_ObjectToWorld,v.pos).xyz;
                o.color=v.color.rgb;
                return o;
            }
            half4 frag(OutputData i) : SV_Target {
                float3 p=i.world;
                float2 d=abs(frac((p.xz-float2(1.5,1.5))/float2(3,4)+.5)-.5)*float2(3,4);
                half light=.90+.1*saturate(1.-dot(d,d)*.27);
                float2 room=abs(p.xz-float2(15,10))-float2(5,3);
                float edge=abs(max(room.x,room.y));
                float border=min(min(p.x,30-p.x),min(p.z,20-p.z));
                float proximity=min(edge,abs(border));
                light*=1.-.23*saturate(1.-proximity*1.6)*saturate(1.-abs(p.y)*1.6);
                half3 c=i.color*light;
                if(p.y>2.90 && i.color.r>.99) c=1;
                #ifndef UNITY_COLORSPACE_GAMMA
                c=GammaToLinearSpace(c);
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
