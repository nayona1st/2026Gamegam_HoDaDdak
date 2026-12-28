// 부활 연출에 쓰는 스프라이트 셰이더. 꿀렁임, 테두리 빛, 하얗게 번쩍이기를 재질마다 골라서 쓴다.
Shader "JHY/SpriteEffect"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        _Flash ("Flash (alpha = amount)", Color) = (1,1,1,0)
        _Glow ("Rim Glow (alpha = strength)", Color) = (0.75,0.35,1,0)
        _Wobble ("Wobble", Float) = 0
        _Pad ("UV Padding", Float) = 1
        _CutTop ("Fade Start (world Y)", Float) = -1000
        _CutBottom ("Fade End (world Y)", Float) = -1001
        [Enum(OneMinusSrcAlpha,10,One,1)] _Dst ("Blend", Float) = 10
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha [_Dst], One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float worldY : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Flash;
                half4 _Glow;
                float _Wobble;
                float _Pad;
                float _CutTop;
                float _CutBottom;
                float _Dst;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                float3 world = TransformObjectToWorld(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                o.positionCS = TransformWorldToHClip(world);
                o.worldY = world.y;
                o.uv = (input.uv - 0.5) * _Pad + 0.5;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            // 바닥은 붙어 있고 위로 갈수록 크게 흔들리면서, 물결이 몸을 타고 올라간다.
            float2 Jelly(float2 uv)
            {
                float t = _Time.y, h = saturate(uv.y);
                float2 move;
                move.x = sin(uv.y * 8.0 - t * 6.5) * 0.016 * (0.35 + h) + sin(t * 3.1) * 0.03 * h * h;
                move.y = sin(uv.x * 9.0 + t * 5.3) * 0.013 * (0.2 + h);
                return uv + move * _Wobble;
            }

            half4 Tex(float2 uv)
            {
                float2 inside = step(0.0, uv) * step(uv, 1.0);
                half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
                c.a *= inside.x * inside.y;
                return c;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = Jelly(input.uv);
                half4 c = Tex(uv);
                if (_Glow.a > 0.0)
                {
                    half around = 0.0;
                    for (int i = 0; i < 12; i++)
                    {
                        float2 way;
                        sincos(i * 0.5235988, way.y, way.x);
                        around += Tex(uv + way * 0.018).a + Tex(uv + way * 0.042).a * 0.7;
                    }
                    half rim = saturate(around / 14.0) * _Glow.a;
                    c.rgb = lerp(_Glow.rgb, c.rgb, c.a);
                    c.a = c.a + (1.0 - c.a) * rim;
                }
                c *= input.color;
                c.rgb = lerp(c.rgb, _Flash.rgb, _Flash.a);
                c.a *= smoothstep(_CutBottom, _CutTop, input.worldY);
                return c;
            }
            ENDHLSL
        }
    }
}
