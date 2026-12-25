Shader "NeoRunner/ImpactFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(float4 vertex:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(vertex);
                o.uv=uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                return half4(1,1,1,tex2D(_MainTex,i.uv).a);
            }
            ENDHLSL
        }
    }
}
