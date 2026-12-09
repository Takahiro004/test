using System.Collections.Generic;
using UnityEngine;

// 献立の食材に手をかざしたときの、商品の形に沿った黄色い光(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Hover Highlight)
// 棚の画面で、プレイヤーの手(カーソル)が献立の食材の商品の上に来たら:
//  - 棚の画面: その商品の形を少し太らせてぼかした光を、商品の後ろに出す(ふちが光って見える。1P・2P それぞれ。ゆっくり明るさが揺れる)
//  - その人の袋の画面: 下の帯の、その食材のシルエット(アイコン)の後ろにも、同じく形に沿った光を出す
// 手が離れたら消える。どの商品に手をかざしているかは UpdatePriceTagHover(TwoPlayerShop2D.Products.cs)が hoveredBy に入れる
// 光の絵は、高額商品の形のオーラと同じ作り方(BuildHalo・MakeAuraHaloSprite。TwoPlayerShop2D.Aura.cs)。太さは Menu Hover Outline Width。
// 形の光が作れない商品(透明が読めない画像など)は、丸くぼやけた光にする
public partial class TwoPlayerShop2D
{
    readonly SpriteRenderer[] shelfHoverGlows = new SpriteRenderer[2];
    readonly Dictionary<GameObject, AuraLook> hoverLooks = new Dictionary<GameObject, AuraLook>();   // 商品ごとの形の光(1回だけ作る)
    readonly Dictionary<Sprite, Sprite> iconHalos = new Dictionary<Sprite, Sprite>();               // アイコンの絵ごとの形の光

    // LateUpdate から毎フレーム(UpdatePriceTagHover のあと)
    void UpdateMenuHover()
    {
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);   // ゆっくり明るさが揺れる
        var c = menuHoverColor;
        Color col = new Color(c.r, c.g, c.b, Mathf.Clamp01(c.a * pulse));
        if (hoverLooks.Count > 60) hoverLooks.Clear();
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var go = hoveredBy[i];
            int ing = -1;   // 献立の食材の何番目か(違えば -1)
            if (menuHoverHighlight && menuMission && p != null && go != null && currentMenu != null && currentMenu.ingredients != null
                && infoOf.TryGetValue(go, out var info))
                ing = System.Array.IndexOf(currentMenu.ingredients, info.name);

            // 棚の商品の後ろの光
            if (shelfHoverGlows[i] == null && ing >= 0)
            {
                shelfHoverGlows[i] = new GameObject($"MenuHoverGlow{i + 1}").AddComponent<SpriteRenderer>();
                shelfHoverGlows[i].gameObject.layer = layerShop;
                shelfHoverGlows[i].sortingOrder = -5;   // 棚の背板より手前・商品より奥
            }
            if (shelfHoverGlows[i] != null)
            {
                bool show = ing >= 0;
                shelfHoverGlows[i].gameObject.SetActive(show);
                if (show) PlaceShelfHoverGlow(shelfHoverGlows[i], go, col);
            }

            // 袋の画面のシルエットの後ろの光
            var panel = menuPanels[i];
            if (panel == null || panel.icons == null) continue;
            if (panel.hoverGlow == null)
            {
                panel.hoverGlow = new GameObject("IconHoverGlow").AddComponent<SpriteRenderer>();
                panel.hoverGlow.transform.SetParent(panel.root, false);
                panel.hoverGlow.gameObject.layer = p.layer;
                panel.hoverGlow.sortingOrder = 1609;   // アイコン(1610)より奥
            }
            bool showIcon = ing >= 0 && ing < panel.icons.Length && panel.icons[ing] != null && panel.root.gameObject.activeInHierarchy;
            panel.hoverGlow.gameObject.SetActive(showIcon);
            if (showIcon) PlaceIconHoverGlow(panel.hoverGlow, panel.icons[ing], col);
        }
    }

    // 棚の商品: 商品の形の光を、商品と同じ位置・向き・大きさで後ろに置く
    void PlaceShelfHoverGlow(SpriteRenderer sr, GameObject go, Color col)
    {
        if (!hoverLooks.TryGetValue(go, out var l))
        {
            l = new AuraLook();
            var saved = go.transform.rotation;
            go.transform.rotation = Quaternion.identity;   // まっすぐな向きで計算する(傾いていてもずれないように)
            float keep = auraSilhouetteWidth;
            auraSilhouetteWidth = Mathf.Max(0.01f, menuHoverOutlineWidth);   // 光の太さ(BuildHalo が使う)
            try { BuildHalo(go, l); }
            finally { go.transform.rotation = saved; auraSilhouetteWidth = keep; }
            hoverLooks[go] = l;
        }
        var tr = go.transform;
        if (l.halo != null)
        {
            sr.sprite = l.halo;
            sr.transform.SetPositionAndRotation(l.haloIsModel ? tr.TransformPoint(l.haloCenter) : tr.position, tr.rotation);
            sr.transform.localScale = l.haloIsModel ? Vector3.one * l.haloWidth * Mathf.Abs(tr.lossyScale.x) : new Vector3(tr.lossyScale.x, tr.lossyScale.y, 1f);
        }
        else
        {
            // 形の光が作れない: 丸くぼやけた光
            sr.sprite = GetAuraSprite(0);
            Rect r = default;
            if (!ShapeRect(go, out r)) return;
            float d = Mathf.Max(r.width, r.height) * 1.4f;
            Vector2 ss = sr.sprite.bounds.size;
            sr.transform.SetPositionAndRotation(r.center, Quaternion.identity);
            sr.transform.localScale = new Vector3(d / ss.x, d / ss.y, 1f);
        }
        sr.color = col;
    }

    // 袋の画面のアイコン: アイコンの絵の形の光を、アイコンと同じ位置・向き・大きさで後ろに置く
    void PlaceIconHoverGlow(SpriteRenderer sr, SpriteRenderer icon, Color col)
    {
        var src = icon.sprite;
        if (src == null) return;
        if (!iconHalos.TryGetValue(src, out var halo))
        {
            // 光の太さ(ゲームの長さ)を、作る絵のピクセルに直す
            float worldW = icon.bounds.size.x;
            float scale = Mathf.Min(1f, HaloMaxSize / Mathf.Max(src.textureRect.width, src.textureRect.height));
            float pxPerWorld = src.textureRect.width * scale / Mathf.Max(0.01f, worldW);
            int widthPx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0.01f, menuHoverOutlineWidth) * pxPerWorld), 1, 40);
            halo = MakeAuraHaloSprite(src, widthPx);
            iconHalos[src] = halo;
        }
        if (halo != null)
        {
            sr.sprite = halo;
            sr.transform.localPosition = icon.transform.localPosition;
            sr.transform.localRotation = icon.transform.localRotation;
            sr.transform.localScale = icon.transform.localScale;
        }
        else
        {
            sr.sprite = GetAuraSprite(0);
            Bounds b = icon.bounds;
            float d = Mathf.Max(b.size.x, b.size.y) * 1.4f;
            Vector2 ss = sr.sprite.bounds.size;
            sr.transform.position = new Vector3(b.center.x, b.center.y, sr.transform.position.z);
            sr.transform.rotation = Quaternion.identity;
            sr.transform.localScale = new Vector3(d / ss.x, d / ss.y, 1f);
        }
        sr.color = col;
    }
}
