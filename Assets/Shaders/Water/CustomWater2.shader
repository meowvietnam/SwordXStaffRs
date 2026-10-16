Shader "Unlit/CustomWater2" {
	Properties {
		[HideInInspector] _MaskTex ("Mask", 2D) = "black" {}
		_BaseColor ("MainColor", Vector) = (0,0.44,0.62,1)
		_ShallowColor ("ShallowColor", Vector) = (1,1,1,1)
		[NoScaleOffset] [Normal] _BumpMap ("Normals", 2D) = "bump" {}
		_NormalTiling ("Normals Tiling", Float) = 1
		_NormalSpeed ("Normals Speed", Float) = 0.2
		_NormalStrength ("Normals Strength", Range(0, 1)) = 0.5
		[NoScaleOffset] _CausticsTex ("Caustics", 2D) = "black" {}
		_CausticsBrightness ("Caustics Brightness", Float) = 2
		_CausticsTiling ("Caustics Tiling", Float) = 0.5
		_CausticsSpeed ("Caustics Speed multiplier", Float) = 0.1
		_CausticsThreshold ("Caustics Threshold", Range(0, 1)) = 0
		_FoamColor ("Foam Color", Vector) = (1,1,1,1)
		[SingleLineTexture] [NoScaleOffset] _FoamTex ("Foam Mask", 2D) = "black" {}
		_FoamSpeed ("Foam Speed", Float) = 0.1
		_FoamTiling ("Foam Tiling", Float) = 0.1
		_FoamCutoff ("Foam Cutoff", Range(0, 1)) = 0
		_EdgeColor ("Edge Color", Vector) = (1,1,1,1)
		_EdgeThreshold ("Edge Threshold", Range(0.001, 0.5)) = 0.5
		_EdgeCutoff ("Edge Cutoff", Range(0.001, 1)) = 0.001
		_IntersectionRippleStrength ("IntersectionRippleStrength", Range(0, 1)) = 0.5
		_IntersectionFalloff ("IntersectionFalloff", Range(0.01, 1)) = 0.5
		_IntersectionRippleDist ("Ripple distance", Float) = 32
		_Test ("Wave", Float) = 1
		_Test2 ("Test2", Range(0, 1)) = 1
		[NoScaleOffset] _NoiseTex ("Edge Noise", 2D) = "black" {}
		_NoiseSpeed ("Noise Speed", Float) = 1
		_NoiseTiling ("Noise Tiling", Float) = 1
		_WaterRect ("Water Rect", Vector) = (-0.5,-0.5,1,1)
	}
	//DummyShaderTextExporter
	SubShader{
		Tags { "RenderType" = "Opaque" }
		LOD 200

		Pass
		{
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4x4 unity_ObjectToWorld;
			float4x4 unity_MatrixVP;

			struct Vertex_Stage_Input
			{
				float4 pos : POSITION;
			};

			struct Vertex_Stage_Output
			{
				float4 pos : SV_POSITION;
			};

			Vertex_Stage_Output vert(Vertex_Stage_Input input)
			{
				Vertex_Stage_Output output;
				output.pos = mul(unity_MatrixVP, mul(unity_ObjectToWorld, input.pos));
				return output;
			}

			float4 frag(Vertex_Stage_Output input) : SV_TARGET
			{
				return float4(1.0, 1.0, 1.0, 1.0); // RGBA
			}

			ENDHLSL
		}
	}
}