// Rebuilt implementation of "Effect/Noise_Mask_Pro".
// The ripped copy was an AssetRipper dummy (opaque, no blending, no vertex color),
// which made every effect render as a solid white/opaque quad.
// Property names are kept identical so the existing materials keep working.
Shader "Effect/Noise_Mask_Pro" {
	Properties {
		[Header(Main)] [HDR] _MainColor ("MainColor", Vector) = (1,1,1,1)
		_ColorIntensity ("ColorIntensity", Range(0, 5)) = 1
		[Header(MainTex)] _MainTex ("MainTex", 2D) = "white" {}
		_MainTex_MoveCenter ("MainTex_Move&Center", Vector) = (0,0,0,0)
		[Enum(Rotate_Maintex,0,Move_Maintex,1)] _Maintex_Rotator ("Maintex_Rotator", Float) = 0
		_Maintex_Rota ("Maintex_Rota", Float) = 0
		[Toggle] _UseCustomData ("Use CustomData", Float) = 0
		[Toggle] _ClampMainUV ("Clamp MainUV", Float) = 0
		[Header(NoiseTex)] _NoiseTex ("NoiseTex", 2D) = "white" {}
		_NoiseTex_MoveCenter ("NoiseTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotate_Noise,0,Move_Noise,1)] _Noise_Rotator ("Noise_Rotator", Float) = 0
		_Noise_Rota ("Noise_Rota", Float) = 0
		[Header(MaskTex)] _MaskTex ("MaskTex", 2D) = "white" {}
		[Toggle] _MaskRA ("MaskRA", Float) = 0
		_MaskTex_MoveCenter ("MaskTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotate_Mask,0,Move_Mask,1)] _Mask_Rotator ("Mask_Rotator", Float) = 0
		_Mask_Rota ("Mask_Rota", Float) = 0
		_MaksPower ("MaksPower", Float) = 1
		[Header(DistortionTex)] _DistortionTex ("DistortionTex", 2D) = "white" {}
		_Distortion ("Distortion", Range(0, 1)) = 0
		_DistortionTex_MoveCenter ("DistortionTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotator_DistortionTex,0,Move_DistortionTex,1)] _DistortionTex_Rotator ("DistortionTex_Rotator", Float) = 0
		_DistortionTex_Rota ("DistortionTex_Rota", Float) = 0
		[Header(Dissolve)] [Toggle] _UseDissolve2 ("Use Dissolve2", Float) = 0
		_DissolveTex ("DissolveTex", 2D) = "white" {}
		_DissolveProgress ("DissolveProgress", Range(0, 1)) = 0
		_DissolveColor ("DissolveColor", Vector) = (0.5,0.5,0.5,0.5)
		_DissolveRange ("DissolveRange", Range(0, 1)) = 0.5
		_DissolveControl ("_DissolveControl", Range(0, 1)) = 0.5
		[Toggle] _DissolveAlphaControl ("_DissolveAlphaControl", Float) = 0
		[Toggle] _CenterDissolve ("CenterDissolve", Float) = 0
		_DissolveMoveSmooth ("Dissolve Move Smooth", Float) = 1
		[Toggle] _DissolveFlip ("Dissolve Flip", Float) = 1
		_DissolveAxisDir ("Dissolve Axis Dir", Vector) = (0,0,0,0)
		_DissolveTex_MoveCenter ("DissolveTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotator_DissolveTex,0,Move_DissolveTex,1)] _DissolveTex_Rotator ("DistortionTex_Rotator", Float) = 0
		_DissolveTex_Rota ("DistortionTex_Rota", Float) = 0
		_PixelSize ("Pixel Size", Float) = 0
		_BloomFactor ("Bloom Factor", Float) = 0
		[Space] [Header(Rendering)] [Enum(Cull Off,0, Cull Front,1, Cull Back,2)] _CullMode ("Culling", Float) = 0
		[KeywordEnum(Additive,Blend,Opaque,Cutout,Transparent,Subtractive,Modulate,BlendZ)] _BlendMode ("Blend Mode", Float) = 1
		_SrcBlend ("SrcBlend", Float) = 5
		_DstBlend ("DstBlend", Float) = 10
		[HideInInspector] _BlendOp ("__blendop", Float) = 0
		_ZWrite ("ZWrite On", Float) = 1
		[Header(Stencil)] [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comparison", Float) = 8
		_Stencil ("Stencil ID", Float) = 0
		[Enum(UnityEngine.Rendering.StencilOp)] _StencilOp ("Stencil Operation", Float) = 0
		_StencilWriteMask ("Stencil Write Mask", Float) = 255
		_StencilReadMask ("Stencil Read Mask", Float) = 255
		_ColorMask ("Color Mask", Float) = 14
		_ZTest ("ZTest", Float) = 4
		_WorldClipHeight ("WorldClipHeight", Float) = -1000000
	}

	SubShader {
		Tags {
			"Queue" = "Transparent"
			"RenderType" = "Transparent"
			"IgnoreProjector" = "True"
			"PreviewType" = "Plane"
		}

		Stencil {
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}

		Blend [_SrcBlend] [_DstBlend]
		BlendOp [_BlendOp]
		Cull [_CullMode]
		ZWrite [_ZWrite]
		ZTest [_ZTest]
		ColorMask [_ColorMask]

		// No LightMode tag: drawn by Built-in RP and by URP (SRPDefaultUnlit).
		Pass {
			Name "Unlit"

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma shader_feature_local USE_MAINTEX
			#pragma shader_feature_local USE_NOISE
			#pragma shader_feature_local USE_MASK
			#pragma shader_feature_local USE_DISTORT
			#pragma shader_feature_local USE_DISSOLVE
			#pragma shader_feature_local USE_DISSOLVE2

			#include "UnityCG.cginc"

			sampler2D _MainTex;
			sampler2D _NoiseTex;
			sampler2D _MaskTex;
			sampler2D _DistortionTex;
			sampler2D _DissolveTex;

			// material properties
				float4 _MainColor;
				float _ColorIntensity;
				float4 _MainTex_ST;
				float4 _MainTex_MoveCenter;
				float _Maintex_Rotator;
				float _Maintex_Rota;
				float _UseCustomData;
				float _ClampMainUV;
				float4 _NoiseTex_ST;
				float4 _NoiseTex_MoveCenter;
				float _Noise_Rotator;
				float _Noise_Rota;
				float4 _MaskTex_ST;
				float _MaskRA;
				float4 _MaskTex_MoveCenter;
				float _Mask_Rotator;
				float _Mask_Rota;
				float _MaksPower;
				float4 _DistortionTex_ST;
				float _Distortion;
				float4 _DistortionTex_MoveCenter;
				float _DistortionTex_Rotator;
				float _DistortionTex_Rota;
				float4 _DissolveTex_ST;
				float _DissolveProgress;
				float4 _DissolveColor;
				float _DissolveRange;
				float _DissolveControl;
				float _DissolveAlphaControl;
				float _CenterDissolve;
				float _DissolveFlip;
				float4 _DissolveTex_MoveCenter;
				float _DissolveTex_Rotator;
				float _DissolveTex_Rota;
				float _PixelSize;
				float _WorldClipHeight;

			struct Attributes {
				float4 positionOS : POSITION;
				float4 color      : COLOR;
				float4 uv         : TEXCOORD0; // xy = uv, zw = particle custom data (optional)
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 color      : COLOR;
				float4 uv         : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// Pan by moveCenter.xy * time; when rotator == 0 also spin by rota (rad/s) around moveCenter.zw.
			float2 AnimateUV(float2 uv, float4 moveCenter, float rotator, float rota) {
				float t = _Time.y;
				if (rotator < 0.5 && rota != 0) {
					float s, c;
					sincos(rota * t, s, c);
					float2 p = uv - moveCenter.zw;
					uv = float2(p.x * c - p.y * s, p.x * s + p.y * c) + moveCenter.zw;
				}
				return uv + moveCenter.xy * t;
			}

			Varyings vert(Attributes v) {
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = UnityObjectToClipPos(v.positionOS);
				o.positionWS = mul(unity_ObjectToWorld, v.positionOS).xyz;
				o.color = v.color;
				o.uv = v.uv;
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				clip(i.positionWS.y - _WorldClipHeight);

				float2 baseUV = i.uv.xy;
				if (_PixelSize > 0) baseUV = floor(baseUV * _PixelSize) / _PixelSize;

				float2 distortOffset = 0;
				#if defined(USE_DISTORT)
					float2 dUV = AnimateUV(TRANSFORM_TEX(baseUV, _DistortionTex), _DistortionTex_MoveCenter, _DistortionTex_Rotator, _DistortionTex_Rota);
					float d = tex2D(_DistortionTex, dUV).r;
					distortOffset = (d - 0.5) * _Distortion;
				#endif

				half4 col = 1;
				#if defined(USE_MAINTEX)
					float2 mUV = AnimateUV(TRANSFORM_TEX(baseUV, _MainTex), _MainTex_MoveCenter, _Maintex_Rotator, _Maintex_Rota) + distortOffset;
					if (_UseCustomData > 0.5) mUV += i.uv.zw;
					col = tex2D(_MainTex, mUV);
					if (_ClampMainUV > 0.5) {
						float2 inside = step(0, mUV) * step(mUV, 1);
						col.a *= inside.x * inside.y;
					}
				#endif

				#if defined(USE_NOISE)
					float2 nUV = AnimateUV(TRANSFORM_TEX(baseUV, _NoiseTex), _NoiseTex_MoveCenter, _Noise_Rotator, _Noise_Rota) + distortOffset;
					half4 n = tex2D(_NoiseTex, nUV);
					col.rgb *= n.rgb;
					col.a *= n.r;
				#endif

				half dissolveByVertexAlpha = _DissolveAlphaControl > 0.5 ? 1 : 0;
				col *= _MainColor;
				col.rgb *= _ColorIntensity * i.color.rgb;
				col.a *= lerp(i.color.a, 1, dissolveByVertexAlpha);

				#if defined(USE_MASK)
					float2 kUV = AnimateUV(TRANSFORM_TEX(baseUV, _MaskTex), _MaskTex_MoveCenter, _Mask_Rotator, _Mask_Rota);
					half4 k = tex2D(_MaskTex, kUV);
					half mv = _MaskRA > 0.5 ? k.a : k.r;
					col.a *= pow(saturate(mv), max(_MaksPower, 0.0001));
				#endif

				#if defined(USE_DISSOLVE) || defined(USE_DISSOLVE2)
					float2 sUV = AnimateUV(TRANSFORM_TEX(baseUV, _DissolveTex), _DissolveTex_MoveCenter, _DissolveTex_Rotator, _DissolveTex_Rota);
					half dv = tex2D(_DissolveTex, sUV).r;
					if (_DissolveFlip < 0.5) dv = 1 - dv;
					if (_CenterDissolve > 0.5) dv *= saturate(1 - length(baseUV - 0.5) * 2);
					half progress = dissolveByVertexAlpha > 0.5 ? (1 - i.color.a) : _DissolveProgress;
					half soft = max(_DissolveRange * 0.5, 0.001);
					half edgeWidth = _DissolveControl * 0.2;
					half threshold = progress * (1 + soft + edgeWidth) - soft * 0.5;
					half visible = smoothstep(threshold - soft * 0.5, threshold + soft * 0.5, dv);
					half edge = 1 - smoothstep(threshold, threshold + edgeWidth + 0.0001, dv);
					col.rgb = lerp(col.rgb, _DissolveColor.rgb * 2, edge * step(0.0001, edgeWidth) * step(0.0001, progress));
					col.a *= visible;
				#endif

				return col;
			}
			ENDCG
		}
	}
	Fallback Off
}
