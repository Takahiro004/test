using UnityEngine;

// エントリーで2人そろったら、カウントダウンの前に、棚の画面の真ん中に大きく献立の紙を出す
// (TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「エントリー画面」→ Menu Reveal Time)
//  - 紙は献立のメモと同じ絵(Menu Memo Sprite。空なら白っぽい四角)。少し傾けて、ぽんと大きくなって出る
//  - 上に「今回の献立」、真ん中に献立名(大きく)、下に食材の絵と名前を横に並べる(絵は商品の画像・3Dモデルを撮った絵)
//  - 紙の左上に、献立のマーク(棚の献立の食材に付くのと同じ。Menu Badge)を大きく出す(大きさ Menu Reveal Badge Size)。
//    「今回の献立」と献立名は、マークにかからない幅に収める
//  - menuRevealTime 秒(5秒)出したら消して、カウントダウンへ(TwoPlayerShop2D.Entry.cs の entryPhase 3)
//  - 献立ミッションが OFF・献立が無い・射的ミニゲーム(サイバーパンク風)のときは出さない
public partial class TwoPlayerShop2D
{
    GameObject menuRevealRoot;
    Transform menuRevealPaper;
    float menuRevealLeft;

    // 出すなら true
    bool StartMenuReveal()
    {
        if (menuRevealTime <= 0f || !menuMission || currentMenu == null || currentMenu.ingredients == null) return false;
        if (cyberTheme && shooterMode) return false;
        BuildMenuReveal();
        menuRevealLeft = menuRevealTime;
        return true;
    }

    // 毎フレーム(entryPhase 3)。終わったら true
    bool UpdateMenuReveal()
    {
        menuRevealLeft -= Time.deltaTime;
        if (menuRevealPaper != null)
        {
            float shown = menuRevealTime - menuRevealLeft;
            float pop = shown < 0.3f ? Mathf.SmoothStep(0.6f, 1.05f, shown / 0.3f) : Mathf.Lerp(1.05f, 1f, Mathf.Clamp01((shown - 0.3f) / 0.15f));   // ぽんと出る
            float fade = menuRevealLeft < 0.25f ? Mathf.Clamp01(menuRevealLeft / 0.25f) : 1f;                                                     // 最後に小さくなって消える
            float k = pop * Mathf.Lerp(0.85f, 1f, fade);
            menuRevealPaper.localScale = new Vector3(k, k, 1f);
        }
        if (menuRevealLeft > 0f) return false;
        if (menuRevealRoot != null) Destroy(menuRevealRoot);
        menuRevealRoot = null;
        menuRevealPaper = null;
        return true;
    }

    void BuildMenuReveal()
    {
        if (menuRevealRoot != null) Destroy(menuRevealRoot);
        menuRevealRoot = new GameObject("MenuReveal");
        menuRevealRoot.layer = layerShop;
        Vector2 sv = ShopViewSize();
        float paperW = sv.x * 0.86f, paperH = Mathf.Min(sv.y * 0.55f, paperW * 1.1f);

        // 紙(傾けて、子に文字と絵をのせる。紙ごと大きさを変えてぽんと出す)
        var paperRoot = new GameObject("Paper").transform;
        paperRoot.SetParent(menuRevealRoot.transform, false);
        paperRoot.gameObject.layer = layerShop;
        paperRoot.localRotation = Quaternion.Euler(0f, 0f, -3f);
        menuRevealPaper = paperRoot;
        var paper = MakeBagPart("Sheet", paperRoot, layerShop, menuMemoSprite != null ? Color.white : new Color(1f, 0.98f, 0.9f), 4950, false);
        var paperSr = paper.GetComponent<SpriteRenderer>();
        if (menuMemoSprite != null) paperSr.sprite = menuMemoSprite;
        Vector2 ps = paperSr.sprite.bounds.size;
        paper.localPosition = Vector3.zero;
        paper.localRotation = Quaternion.identity;   // 紙は親(Paper)と一緒に傾ける
        paper.localScale = new Vector3(paperW / Mathf.Max(0.01f, ps.x), paperH / Mathf.Max(0.01f, ps.y), 1f);

        Color ink = new Color(0.2f, 0.14f, 0.08f);
        // 献立のマーク(左上に大きく)。文字はマークにかからない幅にする(真ん中にそろえるので、左右とも同じだけ空ける)
        bool badgeOn = menuBadge && MenuBadgeSprite != null;
        float badgeD = badgeOn ? Mathf.Min(paperW, paperH) * Mathf.Clamp(menuRevealBadgeSize, 0.05f, 0.5f) : 0f;
        float margin = Mathf.Min(paperW, paperH) * 0.05f;
        float textW = badgeOn ? Mathf.Min(paperW * 0.84f, 2f * (paperW / 2f - margin - badgeD - margin)) : paperW * 0.84f;
        if (badgeOn)
        {
            var badge = new GameObject("MenuBadge").AddComponent<SpriteRenderer>();
            badge.transform.SetParent(paperRoot, false);
            badge.gameObject.layer = layerShop;
            badge.sprite = MenuBadgeSprite;
            badge.sortingOrder = 4953;
            Vector2 bs = badge.sprite.bounds.size;
            float bk = badgeD / Mathf.Max(0.01f, Mathf.Max(bs.x, bs.y));
            badge.transform.localScale = new Vector3(bk, bk, 1f);
            badge.transform.localPosition = new Vector3(-paperW / 2f + margin + badgeD / 2f, paperH / 2f - margin - badgeD / 2f, -0.02f);
            badge.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);   // 少し傾けて、はんこのように
        }

        TextMesh Text(string objName, string s, float y, float maxH, float cap, Color c)
        {
            var tm = MakeText(objName, paperRoot, layerShop, s, c, 4952);
            tm.fontStyle = FontStyle.Bold;
            SetTextSize(tm, FitSize(s, Mathf.Max(paperW * 0.3f, textW), maxH, cap));
            tm.transform.localPosition = new Vector3(0f, y, -0.01f);
            tm.transform.localRotation = Quaternion.identity;
            return tm;
        }
        // 文字は大きめ(2026-12-22 プログラマー)
        Text("Head", "今回の献立", paperH * 0.36f, paperH * 0.13f, paperW / 26f, new Color(0.75f, 0.3f, 0.1f));
        Text("Name", currentMenu.name, paperH * 0.18f, paperH * 0.2f, paperW / 12f, ink);

        // 食材の絵と名前(横に並べる)
        // 名前は全部同じ大きさにそろえて、できるだけ大きく(前は1つずつ枠の幅に収めたので、短い名前だけ大きく・長い名前は小さくなった)。
        // そのため、名前の長い食材ほど広い枠にする(余った幅は同じだけ足す)
        var ings = currentMenu.ingredients;
        int n = ings.Length;
        float gap = paperW * 0.03f;
        float avail = paperW * 0.95f - gap * Mathf.Max(0, n - 1);
        float unitSum = 0f;
        foreach (var ing in ings) unitSum += TextWidthUnits(ing ?? "");
        float nameSize = Mathf.Min(paperW / 34f, paperH * 0.1f / (6.4f * 1.15f), avail / (6.4f * Mathf.Max(0.6f, unitSum)));
        var slotW = new float[n];
        float used = 0f;
        for (int k = 0; k < n; k++) { slotW[k] = 6.4f * nameSize * TextWidthUnits(ings[k] ?? ""); used += slotW[k]; }
        float extra = (avail - used) / Mathf.Max(1, n);
        for (int k = 0; k < n; k++) slotW[k] += extra;
        float iconSize = Mathf.Min(avail / Mathf.Max(1, n) * 0.75f, paperH * 0.3f);
        float cursor = -(avail + gap * Mathf.Max(0, n - 1)) / 2f;
        for (int k = 0; k < n; k++)
        {
            float x = cursor + slotW[k] / 2f;
            cursor += slotW[k] + gap;
            ProductInfo info = null;
            if (productList != null) foreach (var pi in productList) if (pi != null && pi.name == ings[k]) { info = pi; break; }
            var sprite = info != null ? ProductIconSprite(info) : null;
            if (sprite != null)
            {
                var icon = new GameObject($"Icon_{ings[k]}").AddComponent<SpriteRenderer>();
                icon.transform.SetParent(paperRoot, false);
                icon.gameObject.layer = layerShop;
                icon.sprite = sprite;
                icon.sortingOrder = 4951;
                var vis = VisibleBounds(sprite);   // 透明な余白を除いた、見えている所で大きさをそろえる(TwoPlayerShop2D.Menu.cs)
                float fit = iconSize / Mathf.Max(0.01f, Mathf.Max(vis.size.x, vis.size.y));
                icon.transform.localScale = new Vector3(fit, fit, 1f);
                icon.transform.localPosition = new Vector3(x - vis.center.x * fit, -paperH * 0.08f - vis.center.y * fit, -0.01f);
            }
            var name = MakeText($"IngName_{ings[k]}", paperRoot, layerShop, ings[k], ink, 4952);
            name.fontStyle = FontStyle.Bold;
            SetTextSize(name, nameSize);
            name.transform.localPosition = new Vector3(x, -paperH * 0.08f - iconSize * 0.5f - paperH * 0.08f, -0.01f);
            name.transform.localRotation = Quaternion.identity;
        }
        paperRoot.localScale = new Vector3(0.6f, 0.6f, 1f);
    }
}
