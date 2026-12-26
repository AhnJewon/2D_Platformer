// Shows PixelLook's small image on the screen: hard-edged pixels, only the seams between them are blended over one
// screen pixel, so all pixels look equally large also when they are not a whole number of screen pixels.
Shader "Hidden/PixelLook"
{
    Properties { _MainTex ("Image", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 t = i.uv * _MainTex_TexelSize.zw;
                float2 seam = floor(t + 0.5);
                t = seam + clamp((t - seam) / max(fwidth(t), 1e-5), -0.5, 0.5);
                return fixed4(tex2D(_MainTex, t * _MainTex_TexelSize.xy).rgb, 1);
            }
            ENDCG
        }
    }
}
