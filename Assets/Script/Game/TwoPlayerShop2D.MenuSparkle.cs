using System.Collections;
using UnityEngine;

// 献立の食材のアイコン(袋の画面の下の帯)の見せ方(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」)
//  - 棚で献立の食材に手をかざしている・持っている間は、その食材のアイコンをシルエットではなく商品の見た目で出す(Menu Hover Show Look。
//    少し脈打つ。.Menu.cs の UpdateMenuPanel から IsLookingAtIngredient)
//  - 献立の食材が袋に入った瞬間、そのアイコンにキラキラ(Menu Sparkle): まんなかがぱっと光り、星がまわりに散って、またたきながら消える
//    (色 Menu Sparkle Color・長さ Menu Sparkle Time・星の数 Menu Sparkle Count。星の絵はスクリプトで描く。オリジナル)
// (2026-12-15 プログラマー: 前の「手をかざすとシルエットのふちが黄色く光る」の代わり)
public partial class TwoPlayerShop2D
{
    static Sprite sparkleStarSprite;

    // i 番目のプレイヤーが、棚で手をかざしている・持っている商品が、食材 ing か
    bool IsLookingAtIngredient(int i, Player p, string ing)
    {
        var hovered = hoveredBy[i];
        if (hovered != null && infoOf.TryGetValue(hovered, out var a) && a.name == ing) return true;
        if (p.held != null && !p.inBag.Contains(p.held) && infoOf.TryGetValue(p.held, out var b) && b.name == ing) return true;
        return false;
    }

    // アイコンのキラキラ。parent = 献立の帯の入れ物(カメラが上がっても一緒に動く)、center = アイコンの真ん中(parent の中の位置)
    IEnumerator MenuIconSparkle(Transform parent, Vector3 center, float iconSize, int layer)
    {
        if (parent == null) yield break;
        float life = Mathf.Max(0.2f, menuSparkleTime);
        Color col = menuSparkleColor;

        // まんなかの光(ぱっと広がって消える)
        var flash = new GameObject("SparkleFlash").AddComponent<SpriteRenderer>();
        flash.transform.SetParent(parent, false);
        flash.gameObject.layer = layer;
        flash.sprite = GetAuraSprite(0);
        flash.sortingOrder = 1640;   // 帯・アイコン・メモ用紙より手前

        // 星
        int n = Mathf.Clamp(menuSparkleCount, 1, 40);
        var stars = new SpriteRenderer[n];
        var dirs = new Vector2[n];
        var delays = new float[n];
        var sizes = new float[n];
        for (int k = 0; k < n; k++)
        {
            stars[k] = new GameObject("SparkleStar").AddComponent<SpriteRenderer>();
            stars[k].transform.SetParent(parent, false);
            stars[k].gameObject.layer = layer;
            stars[k].sprite = GetSparkleStarSprite();
            stars[k].sortingOrder = 1641;
            float ang = (k + Random.value * 0.6f) / n * Mathf.PI * 2f;
            dirs[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(0.35f, 0.75f) * iconSize;
            delays[k] = Random.Range(0f, 0.3f) * life;
            sizes[k] = Random.Range(0.18f, 0.32f) * iconSize;
        }

        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            if (parent == null) break;
            float u = t / life;
            // 光: 0.6 → 1.6 倍に広がりながら薄くなる
            float fs = iconSize * Mathf.Lerp(0.6f, 1.6f, Mathf.Sqrt(Mathf.Clamp01(u * 2f)));
            SetSize(flash, fs);
            flash.transform.localPosition = center;
            flash.color = new Color(col.r, col.g, col.b, col.a * (1f - Mathf.Clamp01(u * 2f)) * 0.9f);
            for (int k = 0; k < n; k++)
            {
                float v = Mathf.Clamp01((t - delays[k]) / Mathf.Max(0.05f, life - delays[k]));
                // 外へ広がる(はじめは速く、あとはゆっくり)・大きくなって小さくなる・またたく・回る
                float grow = Mathf.Sin(v * Mathf.PI);
                float twinkle = 0.75f + 0.25f * Mathf.Sin((t + k) * 30f);
                SetSize(stars[k], sizes[k] * grow * twinkle);
                stars[k].transform.localPosition = center + (Vector3)(dirs[k] * (1f - (1f - v) * (1f - v)));
                stars[k].transform.localRotation = Quaternion.Euler(0f, 0f, v * 90f + k * 37f);
                stars[k].color = new Color(Mathf.Lerp(1f, col.r, v), Mathf.Lerp(1f, col.g, v), Mathf.Lerp(1f, col.b, v), col.a * (v <= 0f ? 0f : 1f));
            }
            yield return null;
        }
        if (flash != null) Destroy(flash.gameObject);
        foreach (var s in stars) if (s != null) Destroy(s.gameObject);
    }

    // 絵の縦横の長いほうを size(ゲームの長さ)にする
    static void SetSize(SpriteRenderer sr, float size)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 sz = sr.sprite.bounds.size;
        float k = Mathf.Max(0f, size) / Mathf.Max(0.01f, Mathf.Max(sz.x, sz.y));
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    // キラキラの星の絵: 細い4本の光(十字)と、まんなかのぼんやりした光。白(色は SpriteRenderer でかける)
    static Sprite GetSparkleStarSprite()
    {
        if (sparkleStarSprite != null) return sparkleStarSprite;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        float c = (n - 1) / 2f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x - c) / c, dy = Mathf.Abs(y - c) / c;   // 0〜1
                // 十字の光: 真ん中から先へ細くなる(4本のとげ)
                float spike = Mathf.Max(Mathf.Clamp01(1f - dx) * Mathf.Clamp01(1f - dy / Mathf.Max(0.02f, 0.16f * (1f - dx) + 0.01f)),
                                        Mathf.Clamp01(1f - dy) * Mathf.Clamp01(1f - dx / Mathf.Max(0.02f, 0.16f * (1f - dy) + 0.01f)));
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float glow = Mathf.Clamp01(1f - r / 0.45f);
                float a = Mathf.Clamp01(spike + glow * glow * 0.8f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply(true);
        sparkleStarSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return sparkleStarSprite;
    }
}
