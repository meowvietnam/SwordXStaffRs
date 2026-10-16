Shader "Unlit/CustomWater" {
	Properties {
		_MainTex ("Diffuse", 2D) = "white" {}
		_BaseColor ("MainColor", Vector) = (0,0.44,0.62,1)
		_CausticsTex ("Caustics RGB", 2D) = "black" {}
		_CausticsBrightness ("Caustics Brightness", Float) = 2
		_CausticsTiling ("Caustics Tiling", Float) = 0.5
		_CausticsSpeed ("Caustics Speed multiplier", Float) = 0.1
		_CausticsDistortion ("Caustics Distortion", Range(0, 1)) = 0.15
		[Toggle] _Intersection ("Enable Intersection", Float) = 0
		_IntersectionNoise ("Intersection Noise", 2D) = "white" {}
		_IntersectionTiling ("Intersection Tiling", Float) = 0.1
		_IntersectionMask ("Intersection Mask", 2D) = "black" {}
		_IntersectionColor ("Intersection Color", Vector) = (1,1,1,1)
		[IntRange] _IntersectionSize ("Intersection Size", Range(1, 5)) = 2
		_IntersectionSpeed ("Intersection Speed", Float) = 0.1
		_FoamTex ("Foam Mask", 2D) = "black" {}
		_FoamColor ("Foam Color", Vector) = (1,1,1,1)
		_FoamTiling ("Foam Tiling", Float) = 0.1
		_FoamSize ("Foam Cutoff", Range(0.01, 0.999)) = 0.01
		_FoamSpeed ("Foam Speed", Float) = 0.1
		_BumpMap ("Normals", 2D) = "bump" {}
		_NormalTiling ("Normals Tiling", Float) = 1
		_NormalSpeed ("Normals Speed multiplier", Float) = 0.2
		_NormalStrength ("Normals Strength", Range(0, 1)) = 0.5
		_Direction ("Animation direction", Vector) = (1,1,0,0)
		_Speed ("Animation Speed", Float) = 1
		_LightDir ("Light Direction", Vector) = (0,0,1,0)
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