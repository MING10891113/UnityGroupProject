// Team12: world-space (triplanar) surface for walls, floors and the ceiling.
// The restaurant walls are stretched cubes, so normal UVs smear; this shader projects the
// texture in world space instead, so it tiles evenly whatever the object's size.
// Optional two-tone wall: below _SplitY it uses the "Lower" texture (wood panelling), with a
// thin metallic band at the split (only on vertical faces). Set _SplitY very low to disable.
Shader "Team12/WorldTriplanar"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Tile ("Tile size (world units)", Float) = 2
        _Glossiness ("Smoothness", Range(0,1)) = 0.3
        _Metallic ("Metallic", Range(0,1)) = 0

        _LowerTex ("Lower albedo", 2D) = "white" {}
        _LowerColor ("Lower tint", Color) = (1,1,1,1)
        _LowerTile ("Lower tile size", Float) = 1
        _LowerGloss ("Lower smoothness", Range(0,1)) = 0.45
        _SplitY ("Split height (world Y)", Float) = -100000

        _BandWidth ("Band width", Float) = 0.05
        _BandColor ("Band colour", Color) = (0.86,0.66,0.32,1)
        _BandMetal ("Band metallic", Range(0,1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex, _LowerTex;
        fixed4 _Color, _LowerColor, _BandColor;
        float _Tile, _LowerTile, _Glossiness, _Metallic, _LowerGloss, _SplitY, _BandWidth, _BandMetal;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        float3 Triplanar(sampler2D tex, float3 p, float3 n, float tile)
        {
            float3 w = pow(abs(n), 4.0);
            w /= max(w.x + w.y + w.z, 1e-4);
            float3 x = tex2D(tex, p.zy / tile).rgb;
            float3 y = tex2D(tex, p.xz / tile).rgb;
            float3 z = tex2D(tex, p.xy / tile).rgb;
            return x * w.x + y * w.y + z * w.z;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(IN.worldNormal);
            float3 p = IN.worldPos;
            float d = p.y - _SplitY;

            if (d < 0)
            {
                o.Albedo = Triplanar(_LowerTex, p, n, _LowerTile) * _LowerColor.rgb;
                o.Smoothness = _LowerGloss;
                o.Metallic = 0;
            }
            else
            {
                o.Albedo = Triplanar(_MainTex, p, n, _Tile) * _Color.rgb;
                o.Smoothness = _Glossiness;
                o.Metallic = _Metallic;
            }

            if (abs(d) < _BandWidth * 0.5 && abs(n.y) < 0.5)
            {
                o.Albedo = _BandColor.rgb;
                o.Metallic = _BandMetal;
                o.Smoothness = 0.8;
            }
        }
        ENDCG
    }
    FallBack "Diffuse"
}
