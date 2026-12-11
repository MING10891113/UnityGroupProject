// Team12: distance fog for the deferred camera. Unity's built-in fog isn't drawn in deferred
// rendering, so the smoke layer's fog (RenderSettings.fog, exponential squared) is re-applied
// here as an image effect, before transparent objects (smoke sheet, flames) are drawn.
Shader "Hidden/Team12/DeferredFog"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _FogDensity;

            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
                float x = _FogDensity * d;
                float visible = saturate(exp(-x * x));
                return fixed4(lerp(unity_FogColor.rgb, c.rgb, visible), c.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
