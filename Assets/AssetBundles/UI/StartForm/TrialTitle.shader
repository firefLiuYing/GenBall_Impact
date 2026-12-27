Shader "GenBall/Trial Title"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float band(float d, float width)
            {
                return 1 - smoothstep(width, width + .0018, abs(d));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv-float2(.744,.51))*float2(_ScreenParams.x/_ScreenParams.y,1);
                float r = length(p);
                float angle = atan2(p.y,p.x);
                half3 cyan = half3(.12,.84,1);
                half3 ember = half3(1,.38,.055);
                half3 bg = half3(.005,.012,.027) + half3(.012,.086,.16)*exp(-4*r);
                float2 grid = abs(frac(p*13+.5)-.5);
                bg += half3(.006,.015,.021) * (1-smoothstep(.003,.022,min(grid.x,grid.y)));
                bg += cyan*(.14*band(r-.40,.0006) + .08*band(r-.49,.0007));
                bg += cyan*.27*band(r-.377,.006)*step(.78,frac(angle*24.19));
                bg += ember*band(r-.40,.003)*step(.88,frac(angle*.63662+_Time.y*.025));

                // Offset the aperture towards the menu, with a slanted equatorial seam.
                float3 n = float3(p/.30, sqrt(saturate(1-r*r/.09)));
                float seam = p.y+p.x*.28;
                float2 eye = (p+float2(.072,-.02))*float2(1.04,1);
                float lens = length(eye);
                half light = saturate(dot(n,normalize(float3(-.54,.78,.32))));
                half3 shell = lerp(half3(.006,.03,.097), half3(.044,.42,.86),light);
                shell += cyan*.55*pow(1-n.z,4) + pow(light,60)*.28;
                shell *= 1-.72*band(seam,.049);
                shell += cyan*.86*band(seam,.003);
                shell *= 1-.67*band(seam-.13,.001);
                shell = lerp(shell,half3(.005,.02,.055),band(lens,.152));
                shell += cyan*(band(lens-.136,.002) + .23*band(lens-.119,.012));
                shell += ember*band(lens-.119,.008)*step(.7,cos(6*atan2(eye.y,eye.x)+_Time.y*.42));
                shell += cyan*(band(lens,.081) + .6*exp(-15*lens));
                shell += half3(1,1,1)*band(lens,.041);
                half3 col = lerp(bg,shell,band(r,.30));
                col += cyan*.1*exp(-70*abs(r-.30));
                return half4(col,1);
            }
            ENDCG
        }
    }
}
