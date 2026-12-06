Shader "Ruru/UI/RankSticker"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _AuraMode ("Alpha outline mode", Float) = 0
        _AuraShape ("Jacket silhouette", Float) = 0
        _AuraTier ("Lavender tier", Float) = 0
        _AuraTint ("Halo tint", Color) = (1,1,1,1)
        _AuraEnergy ("Halo energy", Range(0,1)) = 0
        _AuraPhase ("Halo phase", Float) = 0
        _AuraMotion ("Halo motion", Range(0,1)) = 0
        _StampEnergy ("Stamp sheen", Range(0,1)) = 0
        _StampSweep ("Stamp sweep", Float) = -1
        _SpriteUV ("Sprite UV bounds", Vector) = (0,0,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            fixed4 _TextureSampleAdd;
            fixed4 _Color;
            float4 _ClipRect;
            float _AuraMode, _AuraEnergy, _AuraPhase, _AuraMotion, _StampEnergy, _StampSweep;
            float4 _AuraTint, _SpriteUV;
            float _AuraShape, _AuraTier;

            float SampleAlpha(float2 uv)
            {
                float2 span=max(_SpriteUV.zw-_SpriteUV.xy,float2(.0001,.0001));
                float2 p=(uv-_SpriteUV.xy)/span;
                float inside=step(0,p.x)*step(p.x,1)*step(0,p.y)*step(p.y,1);
                return tex2D(_MainTex,clamp(uv,_SpriteUV.xy,_SpriteUV.zw)).a*inside;
            }

            // Distance to the convex outer envelope of each authored
            // jacket frame. Continuous distances, not offset alpha copies.
            void AuraEdge(float2 p,float2 a,float2 b,inout float d,inout float side)
            {
                float2 v=b-a;
                float2 w=p-a;
                float l=max(dot(v,v),.000001);
                d=min(d,length(w-v*saturate(dot(w,v)/l)));
                side=min(side,(v.x*w.y-v.y*w.x)*rsqrt(l));
            }

            float JacketDistance(float2 p)
            {
                float d=10;
                float side=10;
                if(_AuraShape>1.5)
                {
                    // Selected 542px frame, including the lower pink wing.
                    AuraEdge(p,float2(.069,.011),float2(.894,.004),d,side);
                    AuraEdge(p,float2(.894,.004),float2(.963,.104),d,side);
                    AuraEdge(p,float2(.963,.104),float2(.998,.918),d,side);
                    AuraEdge(p,float2(.998,.918),float2(.965,.965),d,side);
                    AuraEdge(p,float2(.965,.965),float2(.153,.965),d,side);
                    AuraEdge(p,float2(.153,.965),float2(.074,.888),d,side);
                    AuraEdge(p,float2(.074,.888),float2(.054,.078),d,side);
                    AuraEdge(p,float2(.054,.078),float2(.069,.011),d,side);
                }
                else if(_AuraShape>.5)
                {
                    // Normal 408px frame.
                    AuraEdge(p,float2(.073,.064),float2(.891,.064),d,side);
                    AuraEdge(p,float2(.891,.064),float2(.935,.116),d,side);
                    AuraEdge(p,float2(.935,.116),float2(.935,.912),d,side);
                    AuraEdge(p,float2(.935,.912),float2(.911,.929),d,side);
                    AuraEdge(p,float2(.911,.929),float2(.123,.929),d,side);
                    AuraEdge(p,float2(.123,.929),float2(.069,.878),d,side);
                    AuraEdge(p,float2(.069,.878),float2(.073,.064),d,side);
                }
                else
                {
                    AuraEdge(p,float2(0,0),float2(1,0),d,side);
                    AuraEdge(p,float2(1,0),float2(1,1),d,side);
                    AuraEdge(p,float2(1,1),float2(0,1),d,side);
                    AuraEdge(p,float2(0,1),float2(0,0),d,side);
                }
                return side<0?d:-d;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                fixed4 c;
                c.rgb = lerp(fixed3(1,1,1), tex.rgb, i.color.r) * _Color.rgb;
                c.a = tex.a * i.color.a * _Color.a;
                float2 span=max(_SpriteUV.zw-_SpriteUV.xy,float2(.0001,.0001));
                float2 p=(i.uv-_SpriteUV.xy)/span;
                if(_AuraMode>2.5)
                {
                    // A restrained coloured reflection on the original light
                    // ink only. Dark keylines and the artwork hole stay intact.
                    float luma=dot(tex.rgb,float3(.299,.587,.114));
                    float angle=atan2(p.y-.5,p.x-.5);
                    float phase=lerp(.75,_AuraPhase,_AuraMotion);
                    float sheen=.10+.90*pow(saturate(.5+.5*cos(angle-phase)),9);
                    c.rgb=lerp(_AuraTint.rgb,float3(1,.98,1),.28);
                    c.a=tex.a*smoothstep(.62,.96,luma)*_AuraEnergy*sheen*i.color.a*_Color.a;
                }
                else if(_AuraMode>1.5)
                {
                    // Weak continuous rim, with spatially concentrated
                    // moving highlights. Avoid a uniform backlit rectangle.
                    float2 local=(p-.5)*1.32+.5;
                    float2 q=_SpriteUV.xy+local*span;
                    float signedD=JacketDistance(local);
                    float d=max(0,signedD);
                    float angle=atan2(local.y-.5,local.x-.5);
                    float phase=lerp(.75,_AuraPhase,_AuraMotion);
                    float primary=pow(saturate(.5+.5*cos(angle-phase)),9);
                    float secondary=pow(saturate(.5+.5*cos(angle-phase+2.55)),15);
                    float hot=saturate(primary+.54*secondary);
                    float rim=exp(-pow(d/.009,2));
                    float soft=exp(-pow(d/.020,2));
                    float localLight=exp(-pow(d/.047,2));
                    float lavender=_AuraTier;
                    float3 core=lerp(float3(1,.96,.78),float3(.91,.84,1),lavender);
                    float3 outer=lerp(_AuraTint.rgb,float3(.67,.93,.84),lavender*secondary*.28);
                    c.rgb=lerp(outer,core,saturate(.22+.62*hot)*exp(-d/.030));
                    float envelope=smoothstep(-.012,.003,signedD);
                    float fade=1-smoothstep(.055,.090,d);
                    c.a=saturate(.12*rim+.10*soft+hot*(.33*rim+.29*soft+.21*localLight))*
                        envelope*fade*(1-SampleAlpha(q))*_AuraEnergy*i.color.a*_Color.a;
                }
                else if(_AuraMode>.5)
                {
                    // Expanded sprite canvas; the original alpha supplies the
                    // shape of the quiet outer light. No flat rectangle.
                    float2 q=_SpriteUV.xy+((p-.5)*1.12+.5)*span;
                    float center=SampleAlpha(q);
                    float2 d=span*.016;
                    float nearA=(SampleAlpha(q+float2(d.x,0))+SampleAlpha(q-float2(d.x,0))+
                                 SampleAlpha(q+float2(0,d.y))+SampleAlpha(q-float2(0,d.y)))*.25;
                    d=span*.036;
                    float farA=(SampleAlpha(q+float2(d.x,0))+SampleAlpha(q-float2(d.x,0))+
                                SampleAlpha(q+float2(0,d.y))+SampleAlpha(q-float2(0,d.y))+
                                SampleAlpha(q+d*.707)+SampleAlpha(q-d*.707)+
                                SampleAlpha(q+float2(d.x,-d.y)*.707)+SampleAlpha(q+float2(-d.x,d.y)*.707))*.125;
                    float edge=max(0,nearA-center);
                    float halo=max(0,farA-center);
                    float shimmer=.82+.18*sin((p.x-p.y)*6.283+_AuraPhase);
                    float weight=lerp(1,shimmer,_AuraMotion);
                    c.rgb=_AuraTint.rgb;
                    c.a=saturate(edge*1.15+halo*.8)*_AuraEnergy*weight*i.color.a*_Color.a;
                }
                else if(_StampEnergy>0)
                {
                    // One directional highlight, restricted to the original
                    // bright ink, preserving the dark printed outline.
                    float sweep=1-smoothstep(.018,.17,abs(p.x+.36*p.y-_StampSweep));
                    float lightness=dot(tex.rgb,float3(.299,.587,.114));
                    float inkGuard=smoothstep(.18,.72,lightness);
                    c.rgb=lerp(c.rgb,float3(1,.98,1),sweep*_StampEnergy*inkGuard*.52);
                }
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
