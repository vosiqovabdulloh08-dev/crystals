// Only for "-trailer": adds one picture to a sum, so that several moments make one frame with real motion blur.
Shader "Hidden/FilmAdd"
{
    Properties { _MainTex ("", 2D) = "black" {} _Part ("", Float) = 1 }
    SubShader
    {
        Pass
        {
            Blend One One ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Part;
            v2f_img vert(appdata_img v) { return vert_img(v); }
            float4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex, i.uv) * _Part; }
            ENDHLSL
        }
    }
}
