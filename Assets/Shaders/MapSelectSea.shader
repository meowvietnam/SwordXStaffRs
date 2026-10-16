Shader "Custom/MapSelectSea" {
	Properties {
		[HideInInspector] _MainTex ("MainTex", 2D) = "white" {}
		[NoScaleOffset] _SeaNoiseTex ("SeaNoiseTex", 2D) = "white" {}
		_SeaNoise ("SeaNoise", Vector) = (0.2,0.25,0,0)
		_SeaNoiseStrength ("SeaNoiseStrength", Float) = 0.1
		[NoScaleOffset] _CausticsTex ("Caustics", 2D) = "black" {}
		_CausticsBrightness ("Caustics Brightness", Float) = 2
		_CausticsTiling ("Caustics Tiling", Float) = 0.5
		_CausticsSpeed ("Caustics Speed multiplier", Float) = 0.1
		[NoScaleOffset] [Normal] _BumpMap ("Normals", 2D) = "bump" {}
		_NormalTiling ("Normals Tiling", Float) = 1
		_NormalSpeed ("Normals Speed", Float) = 0.2
		_NormalStrength ("Normals Strength", Range(0, 1)) = 0.5
		[NoScaleOffset] _FoamTex ("Foam", 2D) = "white" {}
		_FoamSpeed ("Foam Speed", Float) = 0.1
		_FoamTiling ("Foam Tiling", Float) = 0.1
		_FoamCutoff ("Foam Cutoff", Range(0, 1)) = 0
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