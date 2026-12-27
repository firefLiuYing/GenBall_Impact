Shader "GenBall/Range Deck"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert
        #pragma target 3.0

        struct Input { float3 worldPos; };

        float stripe(float d, float width, float aa)
        {
            return 1 - smoothstep(width, width + aa, abs(d));
        }

        void surf(Input i, inout SurfaceOutput o)
        {
            // Marks stay in metres as the range is resized.
            float2 p = i.worldPos.xz - float2(1.22, 0);
            float2 aa = max(fwidth(p), .001);
            float2 grid = abs(frac(p*.5 + .5) - .5)*2;
            float seams = max(stripe(grid.x,.008,aa.x), stripe(grid.y,.008,aa.y));
            float lane = abs(p.x)-4.6;
            float rail = stripe(lane, .055, aa.x);
            float marks = stripe(lane-.26,.116,aa.x) * stripe(grid.y,.035,aa.y);
            float radial = length(p-float2(0,7));
            float ring = stripe(radial-4,.038,fwidth(radial));
            float hatch = stripe(lane-.72,.19,aa.x) * step(.55,frac(p.y*1.6+lane*1.6));
            float fade = 1-smoothstep(10,34,distance(i.worldPos,_WorldSpaceCameraPos));
            float3 deck = lerp(float3(.046,.082,.13),float3(.09,.145,.19),step(0,lane));
            deck *= 1-.58*seams*fade;
            deck = lerp(deck,float3(.38,.63,.72),saturate(marks + ring*.56)*fade);
            o.Albedo = lerp(deck,float3(.96,.36,.055),max(rail,hatch*.72)*fade);
            o.Emission = float3(.02,.085,.11)*rail*fade;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
