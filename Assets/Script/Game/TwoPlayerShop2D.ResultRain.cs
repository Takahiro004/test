using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 負けた人の画面の演出「雨」(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「タイムアップ」→ Result Lose Fx = Rain / Result Rain …)
// 残念な感じを出す(2026-12-18 プログラマー: 前の「ガーン」の代わり。ガーンは Result Lose Fx = Gloom で残してある)
//  - 画面の色は、少し暗い青っぽい灰色(Result Rain Start Color)から、暗い青っぽい灰色(End Color)へだんだん暗くなる(Result Gloom Dark Time 秒)
//  - 画面の上のはしに、暗い雲(ぼんやりした灰色の丸をいくつも重ねる。ゆっくり横へ流れる)
//  - 雨: 細い線(下が濃く、上へ消える)が、少しかたむいて(Result Rain Angle)ザーザー降り続ける(1秒に Result Rain Rate つぶ)。
//    地面は無く、画面の下のはしの外まで降る(2026-12-22 プログラマー)。Result Rain Splash を ON にすると、前のように画面の下のほうで止まって水のはね(平たい輪が広がって消える)
//  - 負けの文字(こい紺色に白いふち)は、雨が降り出してから上から重たく落ちてきて、着いたら画面ごとズンと沈む(ガーンと同じ)
//  - 演出は文字より奥・画面の色(3000)より手前(3001)。雲は雨より手前(z で)。絵はすべてスクリプトで描く
public partial class TwoPlayerShop2D
{
    static Sprite rainStreakSprite, rainRippleSprite;

    class RainDrop { public Transform tr; public SpriteRenderer sr; public Vector2 pos, vel; public float endY, len; }
    class RainRipple { public Transform tr; public SpriteRenderer sr; public float age, life, size; }
    class RainCloud { public Transform tr; public SpriteRenderer sr; public float x, y, size, speed; }

    IEnumerator RainRoutine(Player p, Transform root, TextMesh word)
    {
        Rect vis = PlayerVisibleRect(p);
        float W = vis.width, H = vis.height;
        var panel = root.Find("Panel") != null ? root.Find("Panel").GetComponent<SpriteRenderer>() : null;
        Vector3 rootBase = root.position;
        int layer = p.layer;

        // 負けの文字: こい紺色に白いふち。雨が降り出してから落ちてくる
        Vector3 wordBase = Vector3.zero;
        if (word != null)
        {
            word.color = new Color(0.1f, 0.12f, 0.28f);
            AddWordOutline(word, Color.white);
            wordBase = word.transform.position;
            word.gameObject.SetActive(false);
        }

        // 暗い雲(上のはし)
        var clouds = new List<RainCloud>();
        Sprite glow = GetSoftGlowSprite();
        float glowUnit = 1f / glow.bounds.size.x;
        for (int i = 0; i < 14; i++)
        {
            var sr = new GameObject("RainCloud").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.gameObject.layer = layer;
            sr.sprite = glow;
            sr.sortingOrder = 3001;
            float g = Random.Range(0.18f, 0.3f);
            sr.color = new Color(g, g, g + 0.03f, 0f);
            clouds.Add(new RainCloud
            {
                tr = sr.transform, sr = sr,
                x = vis.xMin + W * (i / 13f) + Random.Range(-0.05f, 0.05f) * W,
                y = vis.yMax - H * Random.Range(0.0f, 0.07f),
                size = W * Random.Range(0.35f, 0.6f),
                speed = W * Random.Range(0.01f, 0.03f),
            });
        }

        var drops = new List<RainDrop>();
        var ripples = new List<RainRipple>();
        Sprite streak = GetRainStreakSprite(), ring = GetRainRippleSprite();
        Vector2 streakSize = streak.bounds.size, ringSize = ring.bounds.size;
        float ang = resultRainAngle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang)).normalized;   // 落ちる向き(絵のかたむきと同じ。- で左へ流れる)
        float speed = H * 1.5f;
        float spawnAcc = 0f;

        const float rainStart = 0.15f;   // 雨が降り出す時刻
        const float wordAt = 0.6f;       // 文字が落ち始める時刻
        const float wordFall = 0.28f;    // 文字が落ちてくる時間
        bool landed = false;
        for (float time = 0f; ; time += Time.deltaTime)
        {
            if (root == null) yield break;
            float dt = Time.deltaTime;
            Vector3 shift = root.position - rootBase;   // ズンで沈んだ分

            // 画面の色: だんだん暗い青っぽい灰色へ
            if (panel != null)
                panel.color = Color.Lerp(resultRainStartColor, resultRainEndColor, Mathf.SmoothStep(0f, 1f, time / Mathf.Max(0.1f, resultGloomDarkTime)));

            // 雲: ゆっくり出てきて、横へ流れる(右のはしから出たら左のはしへ)
            float cloudA = Mathf.Clamp01(time / 0.8f);
            foreach (var c in clouds)
            {
                c.x += c.speed * dt;
                if (c.x > vis.xMax + c.size * 0.4f) c.x -= W + c.size * 0.8f;
                c.tr.position = new Vector3(c.x, c.y, -0.4f) + shift;   // 雨(-0.3)より手前
                c.tr.localScale = new Vector3(c.size * glowUnit, c.size * 0.55f * glowUnit, 1f);
                var col = c.sr.color; col.a = 0.95f * cloudA; c.sr.color = col;
            }

            // 雨つぶを出す(だんだん強くなる)
            if (time >= rainStart)
            {
                spawnAcc += Mathf.Max(0f, resultRainRate) * Mathf.Clamp01((time - rainStart) / 0.6f) * dt;
                while (spawnAcc >= 1f)
                {
                    spawnAcc -= 1f;
                    var sr = new GameObject("RainDrop").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(root, false);
                    sr.gameObject.layer = layer;
                    sr.sprite = streak;
                    sr.sortingOrder = 3001;
                    var col = resultRainColor;
                    col.a *= Random.Range(0.5f, 1f);
                    sr.color = col;
                    float len = H * Random.Range(0.05f, 0.1f);
                    float wdt = W * Random.Range(0.004f, 0.007f);
                    sr.transform.localScale = new Vector3(wdt / streakSize.x, len / streakSize.y, 1f);
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, resultRainAngle);
                    float startY = vis.yMax - H * Random.Range(0f, 0.06f);
                    // かたむいて流れる分、上のはしの少し外側からも降らせる
                    float startX = Random.Range(vis.xMin - W * 0.15f, vis.xMax + W * 0.15f);
                    drops.Add(new RainDrop
                    {
                        tr = sr.transform, sr = sr, len = len,
                        pos = new Vector2(startX, startY),
                        vel = dir * speed * Random.Range(0.85f, 1.15f),
                        // Result Rain Splash ON: 画面の下のほうに落ちる(手前・奥のちがい) / OFF(初め): 地面は無く、画面の下のはしの外まで降る
                        endY = resultRainSplash ? vis.yMin + H * Random.Range(0.01f, 0.2f) : vis.yMin - len * 1.2f,
                    });
                }
            }
            // 雨つぶを動かす。下に着いたら水のはね
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.pos += d.vel * dt;
                if (d.pos.y <= d.endY)
                {
                    if (resultRainSplash && d.pos.x > vis.xMin && d.pos.x < vis.xMax && Random.value < 0.7f)
                    {
                        var sr = new GameObject("RainRipple").AddComponent<SpriteRenderer>();
                        sr.transform.SetParent(root, false);
                        sr.gameObject.layer = layer;
                        sr.sprite = ring;
                        sr.sortingOrder = 3001;
                        sr.color = resultRainColor;
                        sr.transform.position = new Vector3(d.pos.x, d.endY, -0.3f) + shift;
                        ripples.Add(new RainRipple { tr = sr.transform, sr = sr, life = Random.Range(0.3f, 0.45f), size = W * Random.Range(0.03f, 0.055f) });
                    }
                    Destroy(d.tr.gameObject);
                    drops.RemoveAt(i);
                    continue;
                }
                d.tr.position = new Vector3(d.pos.x, d.pos.y, -0.3f) + shift;   // 絵の支点は下のはし(雨つぶの先)
            }
            // 水のはね: 平たい輪が広がって消える
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var r = ripples[i];
                r.age += dt;
                float k = r.age / r.life;
                if (k >= 1f) { Destroy(r.tr.gameObject); ripples.RemoveAt(i); continue; }
                float s = r.size * (0.3f + 0.7f * Mathf.Sqrt(k));
                r.tr.localScale = new Vector3(s / ringSize.x, s * 0.3f / ringSize.y, 1f);
                var col = resultRainColor; col.a *= 1f - k; r.sr.color = col;
            }

            // 負けの文字: 上から重たく落ちてきて、少しはねて止まる。着いた瞬間に画面ごとズンと沈む(ガーンと同じ)
            if (word != null && time >= wordAt)
            {
                word.gameObject.SetActive(true);
                float t = (time - wordAt) / wordFall;
                float y;
                if (t < 1f) y = Mathf.Lerp(H * 0.7f, 0f, t * t);
                else y = H * 0.025f * Mathf.Exp(-7f * (t - 1f) * wordFall) * Mathf.Abs(Mathf.Sin((t - 1f) * wordFall * 18f));
                float squash = t >= 1f ? 1f - 0.1f * Mathf.Exp(-10f * (t - 1f) * wordFall) : 1f;
                word.transform.position = wordBase + new Vector3(0f, y, 0f) + shift;
                word.transform.localScale = new Vector3(2f - squash, squash, 1f);
                if (t >= 1f) landed = true;
            }
            if (landed)
            {
                float t2 = time - (wordAt + wordFall);
                float dip = H * 0.03f * Mathf.Exp(-8f * t2) * Mathf.Cos(t2 * 25f);
                root.position = rootBase - new Vector3(0f, dip, 0f);
            }
            yield return null;
        }
    }

    // 雨つぶ1本の絵(白。下のはしが濃く、上へ消える。支点は下のはしの真ん中)。色をかけて使う
    static Sprite GetRainStreakSprite()
    {
        if (rainStreakSprite != null) return rainStreakSprite;
        const int W = 8, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H;   // 0 = 下(先) → 1 = 上
                float edge = Mathf.Clamp01(W / 2f - Mathf.Abs(x + 0.5f - W / 2f));
                px[y * W + x] = new Color(1f, 1f, 1f, edge * (1f - v) * (1f - v));
            }
        tex.SetPixels(px);
        tex.Apply();
        return rainStreakSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
    }

    // 水のはねの輪の絵(白い輪。外も内も透明。色をかけて、平たくして使う)
    static Sprite GetRainRippleSprite()
    {
        if (rainRippleSprite != null) return rainRippleSprite;
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) / 0.1f);
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return rainRippleSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }
}
