Shader "Effect/FullScreen-Polar" {
	Properties {
		_MainTex ("Diffuse", 2D) = "white" {}
		[HDR] _Color ("Tint", Vector) = (1,1,1,1)
		_MainSpeed ("Main Speed", Vector) = (0,0,1,1)
		_MaskTex ("Mask Tex", 2D) = "white" {}
		_MaskStrength ("Mask Strength", Float) = 1
		_MaskAngle ("Mask Angle", Float) = 0
		[Space(20)] [Toggle] _Noise ("Noise", Float) = 0
		_NoiseTex ("Noise Tex", 2D) = "white" {}
		_NoiseSpeed ("Noise Speed", Vector) = (0,0,0,0)
		[Toggle] _Distortion ("Distortion", Float) = 0
		_DistortionTex ("Distortion Tex", 2D) = "black" {}
		_DistortionStrength ("Distortion Strength", Float) = 0
		_DistortionSpeed ("Distortion Speed", Vector) = (0,0,0,0)
		[Toggle] _Polar ("Polar", Float) = 0
		_Angle ("Angle", Float) = 0
		[Enum(UnityEngine.Rendering.BlendMode)] _SourceBlend ("Source Blend", Float) = 5
		[Enum(UnityEngine.Rendering.BlendMode)] _DestBlend ("Dest Blend", Float) = 10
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
			float4 _Color;

			struct Fragment_Stage_Input
			{
				float2 uv : TEXCOORD0;
			};

			float4 frag(Fragment_Stage_Input input) : SV_TARGET
			{
				return _MainTex.Sample(sampler_MainTex, input.uv.xy) * _Color;
			}

			ENDHLSL
		}
	}
	Fallback "Sprites/Default"
}