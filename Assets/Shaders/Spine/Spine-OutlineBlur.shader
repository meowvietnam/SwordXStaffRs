Shader "Spine/OutlineBlur" {
	Properties {
		[NoScaleOffset] _MainTex ("Main Texture", 2D) = "black" {}
		_StencilRef ("Stencil Reference", Float) = 1
		[Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comparison", Float) = 8
		_OutlineWidth ("Outline Width", Range(0, 10)) = 3
		_OutlineColor ("Outline Color", Vector) = (1,1,0,1)
		_OutlineReferenceTexWidth ("Reference Texture Width", Float) = 1024
		_ThresholdEnd ("Outline Threshold", Range(0, 1)) = 0.25
		_OutlineSmoothness ("Outline Smoothness", Range(0, 1)) = 1
		[MaterialToggle(_USE8NEIGHBOURHOOD_ON)] _Use8Neighbourhood ("Sample 8 Neighbours", Float) = 1
		_OutlineOpaqueAlpha ("Opaque Alpha", Range(0, 1)) = 1
		_OutlineMipLevel ("Outline Mip Level", Range(0, 3)) = 0
		[Header(NoiseTex)] [MaterialToggle(_USE_NOISE)] _UseNoise ("UseNoise", Float) = 1
		_NoiseTex ("NoiseTex", 2D) = "white" {}
		_NoiseTex_MoveCenter ("NoiseTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotate_Noise,0,Move_Noise,1)] _Noise_Rotator ("Noise_Rotator", Float) = 0
		_Noise_Rota ("Noise_Rota", Float) = 0
		[Header(DistortionTex)] [MaterialToggle(_USE_DISTORT)] _UseDistort ("UseDistort", Float) = 1
		_DistortionTex ("DistortionTex", 2D) = "white" {}
		_Distortion ("Distortion", Range(0, 1)) = 0
		_DistortionTex_MoveCenter ("DistortionTex_Move&Center", Vector) = (0,0,0.5,0.5)
		[Enum(Rotator_DistortionTex,0,Move_DistortionTex,1)] _DistortionTex_Rotator ("DistortionTex_Rotator", Float) = 0
		_DistortionTex_Rota ("DistortionTex_Rota", Float) = 0
	}
	//DummyShaderTextExporter
	SubShader{
		Tags { "RenderType"="Opaque" }
		LOD 200

		Pass
		{
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4x4 unity_ObjectToWorld;
			float4x4 unity_MatrixVP;
			float4 _MainTex_ST;

			struct Vertex_Stage_Input
			{
				float4 pos : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct Vertex_Stage_Output
			{
				float2 uv : TEXCOORD0;
				float4 pos : SV_POSITION;
			};

			Vertex_Stage_Output vert(Vertex_Stage_Input input)
			{
				Vertex_Stage_Output output;
				output.uv = (input.uv.xy * _MainTex_ST.xy) + _MainTex_ST.zw;
				output.pos = mul(unity_MatrixVP, mul(unity_ObjectToWorld, input.pos));
				return output;
			}

			Texture2D<float4> _MainTex;
			SamplerState sampler_MainTex;

			struct Fragment_Stage_Input
			{
				float2 uv : TEXCOORD0;
			};

			float4 frag(Fragment_Stage_Input input) : SV_TARGET
			{
				return _MainTex.Sample(sampler_MainTex, input.uv.xy);
			}

			ENDHLSL
		}
	}
}