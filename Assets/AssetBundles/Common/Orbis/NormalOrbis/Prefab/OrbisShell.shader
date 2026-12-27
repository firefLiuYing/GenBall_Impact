Shader "GenBall/Orbis Shell"
{
    Properties
    {
        _Armor ("Armor", Color) = (0.08, 0.52, 0.98, 1)
        _Core ("Core", Color) = (0.26, 0.98, 1, 1)
        _Warning ("Dash", Color) = (1, 0.31, 0.04, 1)
        [PerRendererData] _Alert ("Alert", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 center : TEXCOORD2;
            };

            half4 _Armor, _Core, _Warning;
            half _Alert;

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.center = unity_ObjectToWorld._m03_m13_m23;
                return o;
            }

            // Soft edges keep the iris and the safety stripe legible at a distance.
            half inside(float distance, float radius)
            {
                float aa = max(0.004, fwidth(distance) * .57);
                return 1 - smoothstep(radius - aa, radius + aa, distance);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 eye = normalize(_WorldSpaceCameraPos - i.center);
                float facing = saturate(dot(n, eye));
                float r = length(cross(n, eye));
                float band = abs(n.y);
                float3 L = normalize(float3(-.45,.86,-.29));
                half key = saturate(dot(n,L) * .62 + .48);
                half3 paint = lerp(_Armor.rgb, _Warning.rgb, _Alert);
                half3 glow = lerp(_Core.rgb, half3(1,.78,.18), _Alert);
                half3 shell = paint * (.24 + key * .91);
                shell += .36 * pow(saturate(dot(n, normalize(L+eye))), 34);
                shell += half3(.16,.37,.48) * pow(1-facing, 3);
                half3 metal = half3(.018,.035,.075) + .055 * key;
                half3 color = lerp(shell, metal, inside(band,.24));
                color += glow * inside(band,.042) * .83;
                color = lerp(color, metal, inside(r,.58));
                color += paint * inside(abs(r-.50), .032);
                color += glow * (inside(r,.30) + .32 * inside(r,.41));
                color += half3(.5,.48,.42) * inside(r, .15);
                return half4(color,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    FallBack "Diffuse"
}
