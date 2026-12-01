using UnityEngine;

// 献立の食材に手をかざしたときの黄色い枠(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Hover Highlight)
// 棚の画面で、プレイヤーの手(カーソル)が献立の食材の商品の上に来たら:
//  - 棚の画面: その商品を黄色い四角い枠で囲む(1P・2P それぞれ。2人が同じ商品なら枠が重なる)
//  - その人の袋の画面: 下の帯の、その食材のシルエット(アイコン)も黄色い枠で囲む
// 手が離れたら消える。どの商品に手をかざしているかは UpdatePriceTagHover(TwoPlayerShop2D.Products.cs)が hoveredBy に入れる
public partial class TwoPlayerShop2D
{
    readonly Transform[][] shelfHoverFrames = new Transform[2][];   // [プレイヤー][上・下・左・右]

    // LateUpdate から毎フレーム(UpdatePriceTagHover のあと)
    void UpdateMenuHover()
    {
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var go = hoveredBy[i];
            int ing = -1;   // 献立の食材の何番目か(違えば -1)
            if (menuHoverHighlight && menuMission && p != null && go != null && currentMenu != null && currentMenu.ingredients != null
                && infoOf.TryGetValue(go, out var info))
                ing = System.Array.IndexOf(currentMenu.ingredients, info.name);

            // 棚の商品の枠
            if (shelfHoverFrames[i] == null)
            {
                if (ing < 0) { HideMenuPanelFrame(i); continue; }
                shelfHoverFrames[i] = MakeFrameParts($"MenuHoverFrame{i + 1}", null, layerShop, 2750);
            }
            Rect rr = default;
            bool show = ing >= 0 && ShapeRect(go, out rr);
            foreach (var part in shelfHoverFrames[i]) part.gameObject.SetActive(show);
            if (show)
            {
                float pad = menuHoverFrameWidth;
                PlaceFrame(shelfHoverFrames[i], new Rect(rr.xMin - pad, rr.yMin - pad, rr.width + pad * 2f, rr.height + pad * 2f), menuHoverFrameWidth, menuHoverColor);
            }

            // 袋の画面のシルエットの枠
            var panel = menuPanels[i];
            if (panel == null || panel.icons == null) continue;
            if (panel.hoverFrame == null) panel.hoverFrame = MakeFrameParts("IconHoverFrame", panel.root, p.layer, 1612);
            bool showIcon = ing >= 0 && ing < panel.icons.Length && panel.icons[ing] != null && panel.root.gameObject.activeInHierarchy;
            foreach (var part in panel.hoverFrame) part.gameObject.SetActive(showIcon);
            if (showIcon)
            {
                Bounds b = panel.icons[ing].bounds;
                float pad = menuHoverFrameWidth;
                PlaceFrame(panel.hoverFrame, new Rect(b.min.x - pad, b.min.y - pad, b.size.x + pad * 2f, b.size.y + pad * 2f), menuHoverFrameWidth, menuHoverColor);
            }
        }
    }

    void HideMenuPanelFrame(int i)
    {
        var panel = menuPanels[i];
        if (panel != null && panel.hoverFrame != null)
            foreach (var part in panel.hoverFrame) if (part != null) part.gameObject.SetActive(false);
    }

    // 四角い枠の4本(上・下・左・右)
    Transform[] MakeFrameParts(string objName, Transform parent, int layer, int order)
    {
        var parts = new Transform[4];
        for (int k = 0; k < 4; k++) parts[k] = MakeBagPart($"{objName}_{k}", parent, layer, Color.white, order, false);
        return parts;
    }

    // r を囲む枠を置く(太さ w。枠は r の内側に描く)
    static void PlaceFrame(Transform[] parts, Rect r, float w, Color color)
    {
        SetRect(parts[0], r.center.x, r.yMax - w / 2f, r.width, w);
        SetRect(parts[1], r.center.x, r.yMin + w / 2f, r.width, w);
        SetRect(parts[2], r.xMin + w / 2f, r.center.y, w, r.height);
        SetRect(parts[3], r.xMax - w / 2f, r.center.y, w, r.height);
        foreach (var t in parts) t.GetComponent<SpriteRenderer>().color = color;
    }
}
