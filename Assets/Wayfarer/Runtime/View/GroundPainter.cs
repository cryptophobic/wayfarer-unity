using System;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Rounded borders between kinds of ground (a road through grass, sand, flowers) without a
    /// single extra triangle: the ground's colours are painted into a texture several pixels per
    /// tile, and every pixel takes the kind that weighs most around it (the nine nearest tile
    /// centres under a soft bump, plus a little noise), so a staircase of road tiles reads as a winding
    /// road and a lone tile as a rounded patch. Straight edges stay on the tile edges. Tiles at
    /// another height (water, raised sand, blocks) never lend their colour across the step. The
    /// stock URP Lit shader draws it (lighting, shadows), the top faces mapping it by position.
    /// Only the picture: the game still walks the tiles.
    static class GroundPainter
    {
        /// Pixels per tile so the texture stays within 2048 (8 on a small map, 5 on the big one).
        public static int Detail(WorldData w) => Mathf.Clamp(2048 / Mathf.Max(w.Width, w.Height), 2, 8);

        /// color: a tile's colour (as the flat ground had it); offset: its height step (only tiles
        /// at the same step blend); kind: what counts as the same ground (the material id);
        /// pull: how strongly a kind spreads into its neighbours (roads a little, so diagonal
        /// steps of a road stay joined); noise: how ragged the borders are, in tile weights.
        public static Texture2D Paint(WorldData w, Func<int, int, Color32> color, Func<int, int, float> offset,
                                      Func<int, float> pull, float noise, float softness, int seed, Func<int, int, int> kindOf = null,
                                      Func<int, bool> smoothColour = null, float feather = 0.08f, float shadeBlend = 0f)
        {
            int W = w.Width, H = w.Height, k = Detail(w);
            var col = new Color32[W * H];
            var step = new float[W * H];
            var kind = new int[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                col[i] = color(x, y);
                step[i] = offset(x, y);
                kind[i] = kindOf != null ? kindOf(x, y) : w.Tiles[w.Index(x, y)];
            }

            int TW = W * k, TH = H * k;
            var px = new Color32[TW * TH];
            var ks = new int[9];
            var ws = new float[9];
            var idx = new int[9];
            float ox = seed % 1000 * 0.137f, oy = seed / 1000 % 1000 * 0.173f;
            float twoSigma2 = 2f * softness * softness;
            for (int py = 0; py < TH; py++)
            for (int pxX = 0; pxX < TW; pxX++)
            {
                // the pixel in tile space (x east, y south as the tiles run)
                float fx = (pxX + 0.5f) / k, fy = H - (py + 0.5f) / k;
                int tx = Mathf.Min(W - 1, (int)fx), ty = Mathf.Clamp((int)fy, 0, H - 1);
                int own = ty * W + tx;
                // the nine tile centres around it, weighed by a soft bump (softness: its width in tiles)
                int n = 0;
                float total = 0f;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = Mathf.Clamp(tx + dx, 0, W - 1), cy = Mathf.Clamp(ty + dy, 0, H - 1);
                    int t = cy * W + cx;
                    if (Mathf.Abs(step[t] - step[own]) > 0.01f) t = own;   // across a step: counts as our own ground
                    float ddx = tx + dx + 0.5f - fx, ddy = ty + dy + 0.5f - fy;
                    float wgt = Mathf.Exp(-(ddx * ddx + ddy * ddy) / twoSigma2);
                    idx[n] = t; ks[n] = kind[t]; ws[n] = wgt; total += wgt;
                    n++;
                }
                // the kind that weighs most wins; ties broken by noise and by the kind's pull
                int bestKind = kind[own], secondKind = -1;
                float best = float.MinValue, second = float.MinValue;
                for (int a = 0; a < n; a++)
                {
                    float sum = 0f;
                    bool seen = false;
                    for (int b = 0; b < n; b++)
                    {
                        if (ks[b] != ks[a]) continue;
                        if (b < a) { seen = true; break; }
                        sum += ws[b];
                    }
                    if (seen) continue;
                    sum = sum / total + pull(ks[a]);
                    // two sizes of wobble: broad bays and small notches, so no edge runs straight
                    float wobble = Mathf.PerlinNoise(fx * 1.7f + ox + ks[a] * 3.1f, fy * 1.7f + oy) * 0.65f
                                 + Mathf.PerlinNoise(fx * 4.3f - oy + ks[a] * 1.7f, fy * 4.3f + ox) * 0.35f;
                    float score = sum + noise * (wobble - 0.5f);
                    if (score > best) { second = best; secondKind = bestKind; best = score; bestKind = ks[a]; }
                    else if (score > second) { second = score; secondKind = ks[a]; }
                }
                // its colour: the nearest tile of that kind (keeps each tile's own shade)
                int pick = own;
                if (bestKind != kind[own])
                {
                    float near = float.MaxValue;
                    for (int b = 0; b < n; b++)
                    {
                        if (ks[b] != bestKind) continue;
                        int t = idx[b];
                        float dx = t % W + 0.5f - fx, dy = t / W + 0.5f - fy;
                        float d = dx * dx + dy * dy;
                        if (d < near) { near = d; pick = t; }
                    }
                }
                Color32 own32;
                bool flows = smoothColour != null && smoothColour(bestKind);
                if (flows || shadeBlend > 0f)
                {
                    // a kind whose shade flows (the lake bed: shallow to deep): the colours of its
                    // tiles around, mixed by the same soft weights, instead of the nearest one's
                    float r = 0f, g = 0f, bl = 0f, sum = 0f;
                    for (int b = 0; b < n; b++)
                    {
                        if (ks[b] != bestKind) continue;
                        var c = col[idx[b]];
                        r += c.r * ws[b]; g += c.g * ws[b]; bl += c.b * ws[b]; sum += ws[b];
                    }
                    own32 = sum > 0f ? new Color32((byte)(r / sum), (byte)(g / sum), (byte)(bl / sum), 255) : col[pick];
                    if (!flows) own32 = Color32.Lerp(col[pick], own32, shadeBlend);   // its own shade, softened at the edges
                }
                else own32 = col[pick];
                // right at a border the two grounds fade into each other over a pixel or two
                if (feather > 0f && secondKind >= 0 && secondKind != bestKind && best - second < feather)
                {
                    int other = -1;
                    float near = float.MaxValue;
                    for (int b = 0; b < n; b++)
                    {
                        if (ks[b] != secondKind) continue;
                        int t = idx[b];
                        float dx = t % W + 0.5f - fx, dy = t / W + 0.5f - fy;
                        float d = dx * dx + dy * dy;
                        if (d < near) { near = d; other = t; }
                    }
                    if (other >= 0)
                        own32 = Color32.Lerp(own32, col[other], 0.5f - 0.5f * (best - second) / feather);
                }
                px[py * TW + pxX] = own32;
            }

            var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, true)
            {
                name = "Ground", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
