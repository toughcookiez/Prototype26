Shader "Hidden/Retro"
{
    // Full-screen look: pixelation, posterized colours, a per-biome tint, neon edge glow (HDR, so bloom picks it up),
    // plus a biome overlay (heat shimmer / frost / grime). Values come from RetroStyle.cs as globals.
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always Blend Off

        Pass
        {
            Name "Retro"

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag

            float _RetroOn;
            float _RetroHeight;     // virtual vertical resolution (pixel size)
            float _RetroLevels;     // colour steps per channel
            float4 _RetroTint;      // rgb tint, a = amount
            float4 _RetroEdge;      // rgb neon edge colour, a = strength
            float _RetroShimmer;    // heat haze
            float _RetroFrost;      // icy screen edges
            float _RetroGrime;      // dark scanlines / vignette grime
            float _RetroSnow;       // falling snow

            // Pixel-sized snowflakes in a few layers, drifting down and swaying
            float Snow(float2 pp)
            {
                float hit = 0;
                for (int i = 0; i < 3; i++)
                {
                    float cell = 16.0 + 9.0 * i;
                    float speed = 16.0 + 11.0 * i;
                    float2 s = pp;
                    s.x += sin(_Time.y * 0.8 + pp.y * 0.04 + i * 2.0) * 4.0;
                    s.y += _Time.y * speed;
                    float2 id = floor(s / cell);
                    float h = frac(sin(dot(id + i * 17.0, float2(12.9898, 78.233))) * 43758.5453);
                    float2 fp = floor(float2(frac(h * 7.3), frac(h * 13.1)) * (cell - 2.0));
                    float2 local = floor(s - id * cell);
                    float onFlake = step(abs(local.x - fp.x), 0.5) * step(abs(local.y - fp.y), 0.5) * step(0.45, h);
                    hit = max(hit, onFlake * (1.0 - 0.2 * i));
                }
                return hit;
            }

            float3 Fetch(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BlitTexture, sampler_PointClamp, uv).rgb;
            }

            float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

            // UI text drawn with UI/RetroText pushes the alpha channel above 1 (see that shader); 1 = text, 0 = anything else
            float IsText(float2 uv)
            {
                return step(1.02, SAMPLE_TEXTURE2D(_BlitTexture, sampler_PointClamp, uv).a);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float3 original = Fetch(uv);
                if (_RetroOn < 0.5) return float4(original, 1);

                // Heat shimmer: wavy horizontal wobble that grows toward the bottom
                uv.x += sin(uv.y * 70.0 + _Time.y * 2.5) * 0.0012 * _RetroShimmer * (1.2 - uv.y);

                // Pixelate
                float2 res = float2(_RetroHeight * _ScreenParams.x / _ScreenParams.y, _RetroHeight);
                float2 puv = (floor(uv * res) + 0.5) / res;
                float2 px = 1.0 / res;

                float3 c = Fetch(puv);

                // Neon outline: where neighbouring pixels differ in brightness, glow in the biome's edge colour
                float l = Luma(c);
                float d = abs(l - Luma(Fetch(puv + float2(px.x, 0))))
                        + abs(l - Luma(Fetch(puv - float2(px.x, 0))))
                        + abs(l - Luma(Fetch(puv + float2(0, px.y))))
                        + abs(l - Luma(Fetch(puv - float2(0, px.y))));
                float edge = smoothstep(0.06, 0.25, d);

                // Text pixels, and the pixels right next to them, get no neon glow
                float isText = IsText(puv);
                float nearText = max(max(isText, IsText(puv + float2(px.x, 0))), max(IsText(puv - float2(px.x, 0)), max(IsText(puv + float2(0, px.y)), IsText(puv - float2(0, px.y)))));
                edge *= 1.0 - nearText;
                float3 raw = c;

                // Posterize, then tint
                float lv = max(_RetroLevels, 2.0);
                c = floor(c * lv + 0.5) / lv;
                c = lerp(c, c * _RetroTint.rgb, _RetroTint.a);

                // Edges are added after posterizing and pushed above 1 so bloom makes them glow
                c += _RetroEdge.rgb * edge * _RetroEdge.a * 1.6;

                // Biome overlays
                float2 q = input.texcoord - 0.5;
                float rim = smoothstep(0.30, 0.75, length(q * float2(1.0, 1.4)));
                float frostRim = smoothstep(0.55, 0.85, length(q * float2(1.0, 1.4)));
                c = lerp(c, float3(0.80, 0.93, 1.0), frostRim * _RetroFrost * 0.5);               // frost creeping in
                c *= 1.0 - rim * _RetroGrime * 0.5;                                                // dark grimy corners
                c += Snow(floor(puv * res)) * _RetroSnow * 0.9;                                    // falling snow
                float row = frac(puv.y * res.y * 0.5);
                c *= 1.0 - step(0.5, row) * 0.07 * _RetroGrime;                                    // faint scanlines

                // Text keeps its own colours: undo the posterizing, tint and overlays on its pixels (it stays pixelated)
                c = lerp(c, raw, isText);

                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
