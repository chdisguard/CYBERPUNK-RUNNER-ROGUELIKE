Shader "NeoRunner/RegionEdge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Edge ("Clip edge", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Edge;
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float distanceToEdge:TEXCOORD1;
                half4 color:COLOR;
                float2 grid:TEXCOORD2;
            };
            Varyings vert(float4 vertex:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(vertex);
                float pixel=mul(unity_ObjectToWorld,vertex).x*32+240;
                o.distanceToEdge=(pixel-_Edge.x)*_Edge.y;
                o.uv=uv;
                o.grid=mul(unity_ObjectToWorld,vertex).xy*32;
                o.color=color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                // Sample all parallax art on the same 32-pixel world grid as the runner.
                float2 dx=ddx(i.uv)/max(0.00001,ddx(i.grid.x));
                float sy=ddy(i.grid.y);
                float2 dy=ddy(i.uv)*sign(sy)/max(0.00001,abs(sy));
                float2 shift=0.5-frac(i.grid);
                float2 p=i.uv+shift.x*dx+shift.y*dy;
                float2 a=(dx+dy)*0.24, b=(dx-dy)*0.24;
                half4 c=(tex2D(_MainTex,p+a)+tex2D(_MainTex,p-a)+tex2D(_MainTex,p+b)+tex2D(_MainTex,p-b))*0.25;
                clip(i.distanceToEdge);
                return c*i.color;
            }
            ENDHLSL
        }
    }
}
