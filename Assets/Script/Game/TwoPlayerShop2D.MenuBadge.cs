using System.Collections.Generic;
using UnityEngine;

// 献立のマーク(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Badge)
// どれが献立の食材か分かるように、同じマークを2か所にいつも出す:
//  - 棚の画面: 棚に並んでいる献立の食材の左上(商品の見た目の範囲の左上の角。Menu Badge Size・Menu Badge Offset)。
//    棚から取ったら消す(手で持っている間・袋の中には出さない。2026-12-15 プログラマー)
//  - 1P/2P の袋の画面: 下の帯の献立のメモ用紙の左上の角(Menu Badge Memo Size)。用紙と一緒に傾ける
// マークの絵は Menu Badge Sprite。空ならスクリプトで描く(オレンジの丸に、白いお茶わんとおはし。オリジナル)
// マークは商品の子にしない(商品の大きさ・当たり判定・オーラの計算に入らないように)。LateUpdate から毎フレーム商品に付いていく
// (2026-12-15 プログラマー: 前の「献立の食材に手をかざすと黄色く光る」はやめて、これにした)
public partial class TwoPlayerShop2D
{
    const int MenuBadgeShelfOrder = 2650;   // 棚の商品より手前・値札(2700)と手のカーソル(2900)より奥
    readonly Dictionary<GameObject, SpriteRenderer> shelfBadges = new Dictionary<GameObject, SpriteRenderer>();
    readonly List<GameObject> shelfBadgeRemove = new List<GameObject>();
    readonly HashSet<GameObject> shelfBadgeUsed = new HashSet<GameObject>();
    static Sprite menuBadgeDrawn;

    Sprite MenuBadgeSprite => menuBadgeSprite != null ? menuBadgeSprite : GetDrawnMenuBadge();

    // 棚に並んでいる献立の食材の左上にマークを出す(LateUpdate から毎フレーム)
    void UpdateShelfMenuBadges()
    {
        shelfBadgeUsed.Clear();
        bool on = menuBadge && menuMission && currentMenu != null && currentMenu.ingredients != null && !shooterOn;
        if (on)
        {
            var sprite = MenuBadgeSprite;
            float size = Mathf.Max(0.05f, menuBadgeSize);
            foreach (var slot in slots)
            {
                var go = slot.go;
                if (go == null || !go.activeInHierarchy || !slotOf.ContainsKey(go)) continue;
                if (!infoOf.TryGetValue(go, out var info) || System.Array.IndexOf(currentMenu.ingredients, info.name) < 0) continue;
                if (!ProductLookBounds(go, out var b)) continue;

                if (!shelfBadges.TryGetValue(go, out var sr) || sr == null)
                {
                    sr = new GameObject($"MenuBadge_{go.name}").AddComponent<SpriteRenderer>();
                    sr.gameObject.layer = layerShop;
                    sr.sortingOrder = MenuBadgeShelfOrder;
                    shelfBadges[go] = sr;
                }
                sr.sprite = sprite;
                Vector2 sz = sprite.bounds.size;
                float k = size / Mathf.Max(0.01f, Mathf.Max(sz.x, sz.y));
                sr.transform.localScale = new Vector3(k, k, 1f);
                // 商品の左上の角に、マークの真ん中を置く(少し内側へ menuBadgeOffset)
                sr.transform.position = new Vector3(b.min.x + menuBadgeOffset.x, b.max.y + menuBadgeOffset.y, -0.5f);
                sr.transform.rotation = Quaternion.identity;
                if (!sr.gameObject.activeSelf) sr.gameObject.SetActive(true);
                shelfBadgeUsed.Add(go);
            }
        }

        // 棚から取られた・消えた・献立の食材でなくなった商品のマークは消す
        shelfBadgeRemove.Clear();
        foreach (var kv in shelfBadges)
            if (kv.Key == null || !shelfBadgeUsed.Contains(kv.Key)) shelfBadgeRemove.Add(kv.Key);
        foreach (var go in shelfBadgeRemove)
        {
            if (shelfBadges.TryGetValue(go, out var sr) && sr != null) Destroy(sr.gameObject);
            shelfBadges.Remove(go);
        }
    }

    // 商品の見た目(絵・3Dモデル)の範囲。文字は入れない
    static bool ProductLookBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.GetComponent<TextMesh>() != null) continue;
            if (r is SpriteRenderer s && s.sprite == null) continue;   // 3Dモデルの商品の親の、絵の無い SpriteRenderer
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    // 袋の画面の献立のメモ用紙の左上の角にマークを出す(LayoutMenuPanel のあとに、用紙の大きさが決まってから)
    void PlaceMemoBadge(MenuPanel panel, float paperW, float paperH)
    {
        if (panel.badge == null)
        {
            panel.badge = new GameObject("MemoBadge").AddComponent<SpriteRenderer>();
            panel.badge.transform.SetParent(panel.root, false);
            panel.badge.gameObject.layer = panel.root.gameObject.layer;
            panel.badge.sortingOrder = 1630;   // メモ用紙(1620)と文字(1625)より手前
        }
        bool on = menuBadge && menuMission;
        panel.badge.gameObject.SetActive(on);
        if (!on) return;
        var sprite = MenuBadgeSprite;
        panel.badge.sprite = sprite;
        Vector2 sz = sprite.bounds.size;
        float size = paperH * Mathf.Max(0.01f, menuBadgeMemoSize);
        float k = size / Mathf.Max(0.01f, Mathf.Max(sz.x, sz.y));
        panel.badge.transform.localScale = new Vector3(k, k, 1f);
        panel.badge.transform.localRotation = panel.paper.localRotation;
        // 用紙の左上の角に、マークの真ん中を置く(少しはみ出す。シールを貼ったように)
        panel.badge.transform.localPosition = panel.paper.localPosition
            + panel.paper.localRotation * new Vector3(-paperW / 2f + size * 0.15f, paperH / 2f - size * 0.15f, 0f);
    }

    // スクリプトで描く献立のマーク: オレンジの丸(白いふち)に、白いお茶わん(ごはんの山)とおはし
    static Sprite GetDrawnMenuBadge()
    {
        if (menuBadgeDrawn != null) return menuBadgeDrawn;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        Color orange = new Color(1f, 0.5f, 0.1f), dark = new Color(0.55f, 0.22f, 0f), white = Color.white;
        float c = n / 2f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 4点で測って、ふちをなめらかにする
                Color sum = Color.clear;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float fx = (x + 0.25f + sx * 0.5f - c) / c, fy = (y + 0.25f + sy * 0.5f - c) / c;   // -1〜1(上が +)
                        sum += BadgeColorAt(fx, fy, orange, dark, white);
                    }
                px[y * n + x] = sum / 4f;
            }
        tex.SetPixels(px);
        tex.Apply(true);
        menuBadgeDrawn = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return menuBadgeDrawn;
    }

    static Color BadgeColorAt(float x, float y, Color orange, Color dark, Color white)
    {
        float r = Mathf.Sqrt(x * x + y * y);
        if (r > 0.98f) return Color.clear;
        if (r > 0.9f) return dark;    // いちばん外のこげ茶のふち(白い棚の上でも見える)
        if (r > 0.8f) return white;   // 白いふち
        // おはし(右上から左下へ斜めの2本。お茶わんより奥)
        bool chopstick = false;
        for (int i = 0; i < 2; i++)
        {
            float ox = i * 0.2f;
            // 線 (0.55+ox, 0.6) → (-0.05+ox, -0.05) の近く
            Vector2 a = new Vector2(0.55f + ox, 0.62f), bb = new Vector2(-0.05f + ox, -0.02f), q = new Vector2(x, y);
            Vector2 ab = bb - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
            if ((a + ab * t - q).magnitude < 0.04f) chopstick = true;
        }
        // お茶わん: 下半分の半円(少し平たい)と、足(台)
        bool bowl = y <= -0.02f && y >= -0.5f && (x * x) / (0.56f * 0.56f) + (y + 0.02f) * (y + 0.02f) / (0.48f * 0.48f) <= 1f;
        bool foot = y < -0.48f && y > -0.6f && Mathf.Abs(x) < 0.2f;
        // ごはんの山(お茶わんの上のふくらみ)
        bool rice = y > -0.02f && (x * x) / (0.5f * 0.5f) + (y + 0.02f) * (y + 0.02f) / (0.28f * 0.28f) <= 1f;
        if (bowl && y > -0.09f) return dark;   // お茶わんのふち(ごはんとの境目)
        if (bowl || foot) return white;
        if (rice) return new Color(1f, 0.95f, 0.85f);
        if (chopstick) return white;
        return orange;
    }
}
