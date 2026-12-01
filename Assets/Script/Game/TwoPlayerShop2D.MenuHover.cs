using UnityEngine;

// 献立の食材に手をかざしたときの黄色いモヤ(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Hover Highlight)
// 棚の画面で、プレイヤーの手(カーソル)が献立の食材の商品の上に来たら:
//  - 棚の画面: その商品の後ろに、ふちがぼやけた黄色い光(モヤ)を出す(1P・2P それぞれ。高額商品のオーラより控えめ。ゆっくり明るさが揺れる)
//  - その人の袋の画面: 下の帯の、その食材のシルエット(アイコン)の後ろにも同じモヤを出す
// 手が離れたら消える。どの商品に手をかざしているかは UpdatePriceTagHover(TwoPlayerShop2D.Products.cs)が hoveredBy に入れる
// 光の絵は、高額商品のオーラと同じ、ふちが波打って外へ薄くなる白い光(GetAuraSprite。TwoPlayerShop2D.Aura.cs)に色をかけたもの
public partial class TwoPlayerShop2D
{
    readonly SpriteRenderer[] shelfHoverGlows = new SpriteRenderer[2];

    // LateUpdate から毎フレーム(UpdatePriceTagHover のあと)
    void UpdateMenuHover()
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 4f);   // ゆっくり明るさが揺れる
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var go = hoveredBy[i];
            int ing = -1;   // 献立の食材の何番目か(違えば -1)
            if (menuHoverHighlight && menuMission && p != null && go != null && currentMenu != null && currentMenu.ingredients != null
                && infoOf.TryGetValue(go, out var info))
                ing = System.Array.IndexOf(currentMenu.ingredients, info.name);

            // 棚の商品の後ろのモヤ
            if (shelfHoverGlows[i] == null && ing >= 0)
                shelfHoverGlows[i] = MakeHoverGlow($"MenuHoverGlow{i + 1}", null, layerShop, -5);   // 棚の背板より手前・商品より奥
            if (shelfHoverGlows[i] != null)
            {
                Rect r = default;
                bool show = ing >= 0 && ShapeRect(go, out r);
                shelfHoverGlows[i].gameObject.SetActive(show);
                if (show) PlaceGlow(shelfHoverGlows[i], r.center, Mathf.Max(r.width, r.height), pulse);
            }

            // 袋の画面のシルエットの後ろのモヤ
            var panel = menuPanels[i];
            if (panel == null || panel.icons == null) continue;
            if (panel.hoverGlow == null) panel.hoverGlow = MakeHoverGlow("IconHoverGlow", panel.root, p.layer, 1609);   // アイコン(1610)より奥
            bool showIcon = ing >= 0 && ing < panel.icons.Length && panel.icons[ing] != null && panel.root.gameObject.activeInHierarchy;
            panel.hoverGlow.gameObject.SetActive(showIcon);
            if (showIcon)
            {
                Bounds b = panel.icons[ing].bounds;
                PlaceGlow(panel.hoverGlow, b.center, Mathf.Max(b.size.x, b.size.y), pulse);
            }
        }
    }

    SpriteRenderer MakeHoverGlow(string objName, Transform parent, int layer, int order)
    {
        var sr = new GameObject(objName).AddComponent<SpriteRenderer>();
        if (parent != null) sr.transform.SetParent(parent, false);
        sr.gameObject.layer = layer;
        sr.sprite = GetAuraSprite(0);
        sr.sortingOrder = order;
        return sr;
    }

    // size(商品の縦横の長いほう)の menuHoverGlowSize 倍の大きさで、center に置く
    void PlaceGlow(SpriteRenderer sr, Vector2 center, float size, float pulse)
    {
        float d = Mathf.Max(0.1f, size) * Mathf.Max(0.5f, menuHoverGlowSize);
        Vector2 ss = sr.sprite.bounds.size;
        sr.transform.position = new Vector3(center.x, center.y, sr.transform.position.z);
        sr.transform.localScale = new Vector3(d / ss.x, d / ss.y, 1f);
        var c = menuHoverColor;
        sr.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(c.a * pulse));
    }
}
