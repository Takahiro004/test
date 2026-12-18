using System.Collections.Generic;
using UnityEngine;

// 献立がそろったあとの、袋の画面のメモ用紙(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Memo Dish Done)
// そろったら、食材の一覧の代わりに、上から「○○完成！」・料理の絵・「これから入れる商品の」・大きく「金額UP！」を出す(何倍かは書かない)(用紙と一緒に傾ける)。
//  - 料理の絵は、料理の3Dモデル(Resources/Dishes/。.DishFx.cs の DishModelFiles)を、演出と同じ向き(手前にかたむけて少し回す)で撮影した画像。
//    献立ごとに1回だけ撮る。モデルが無い献立は、絵の代わりに献立のマーク(MenuBadgeSprite)
//  - .Menu.cs の UpdateMenuPanel から LayoutDoneMemo。そろう前は HideDoneMemo で隠す
// (2026-12-18 プログラマー: 案B「料理の絵＋文字」)
public partial class TwoPlayerShop2D
{
    readonly Dictionary<string, Sprite> dishIcons = new Dictionary<string, Sprite>();

    void HideDoneMemo(MenuPanel panel)
    {
        if (panel.dish != null) panel.dish.gameObject.SetActive(false);
        if (panel.bonusLabel != null) panel.bonusLabel.gameObject.SetActive(false);
        if (panel.bonusRate != null) panel.bonusRate.gameObject.SetActive(false);
    }

    void LayoutDoneMemo(MenuPanel panel, Player p, float paperW, float paperH)
    {
        int layer = panel.root.gameObject.layer;
        if (panel.dish == null)
        {
            panel.dish = new GameObject("MemoDish").AddComponent<SpriteRenderer>();
            panel.dish.transform.SetParent(panel.root, false);
            panel.dish.gameObject.layer = layer;
            panel.dish.sortingOrder = 1624;   // メモ用紙(1620)より手前、文字(1625)より奥
        }
        if (panel.bonusLabel == null)
            panel.bonusLabel = MakeText("MemoBonusLabel", panel.root, layer, "これから入れる商品の", new Color(0.82f, 0.54f, 0f), 1625);
        if (panel.bonusRate == null)
        {
            panel.bonusRate = MakeText("MemoBonusRate", panel.root, layer, "", new Color(0.86f, 0.22f, 0.1f), 1626);
            panel.bonusRate.fontStyle = FontStyle.Bold;
        }
        panel.dish.gameObject.SetActive(true);
        panel.bonusLabel.gameObject.SetActive(true);
        panel.bonusRate.gameObject.SetActive(true);
        panel.memo.text = "";

        Quaternion rot = panel.paper.localRotation;
        Vector3 Pos(float fromTop) => panel.paper.localPosition + rot * new Vector3(0f, paperH / 2f - paperH * fromTop, 0f);
        float textW = paperW * 0.84f;

        // 上: 「○○完成！」
        panel.title.anchor = TextAnchor.MiddleCenter;
        panel.title.alignment = TextAlignment.Center;
        panel.title.text = $"{currentMenu.name} 完成！";
        float titleSize = paperH * 0.15f / 6.4f;
        SetTextSize(panel.title, titleSize);
        panel.title.transform.localRotation = rot;
        FitTextWidth(panel.title, titleSize, textW);
        panel.title.transform.localPosition = Pos(0.14f);

        // まんなか: 料理の絵(幅 80%・高さ 40% の枠に収める)
        Sprite sprite = DishIconSprite(currentMenu.name);
        if (sprite == null) sprite = MenuBadgeSprite;
        panel.dish.sprite = sprite;
        Vector2 sz = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
        float k = Mathf.Min(paperW * 0.8f / Mathf.Max(0.01f, sz.x), paperH * 0.4f / Mathf.Max(0.01f, sz.y));
        panel.dish.transform.localScale = new Vector3(k, k, 1f);
        panel.dish.transform.localRotation = rot;
        panel.dish.transform.localPosition = Pos(0.43f);

        // 下: 「これから入れる商品の」と、大きく「金額UP！」
        float labelSize = paperH * 0.11f / 6.4f;
        SetTextSize(panel.bonusLabel, labelSize);
        panel.bonusLabel.transform.localRotation = rot;
        FitTextWidth(panel.bonusLabel, labelSize, textW);
        panel.bonusLabel.transform.localPosition = Pos(0.69f);

        panel.bonusRate.text = "金額UP！";
        float rateSize = paperH * 0.2f / 6.4f;
        SetTextSize(panel.bonusRate, rateSize);
        panel.bonusRate.transform.localRotation = rot;
        FitTextWidth(panel.bonusRate, rateSize, textW);
        panel.bonusRate.transform.localPosition = Pos(0.85f);
    }

    // 料理の3Dモデルを、演出(.DishFx.cs)と同じ向きで撮った画像。献立ごとに1回。モデルが無ければ null
    Sprite DishIconSprite(string menuName)
    {
        if (string.IsNullOrEmpty(menuName)) return null;
        if (dishIcons.TryGetValue(menuName, out var cached)) return cached;
        dishIcons[menuName] = null;   // 撮れなかったときも、毎フレーム撮り直さない
        var prefab = LoadDishModel(menuName);
        if (prefab == null) return null;

        Quaternion look = Quaternion.Euler(-menuDishFxTilt, 0f, 0f) * Quaternion.Euler(0f, -25f, 0f)
                          * Quaternion.Euler(menuDishFxModelRotation) * prefab.transform.localRotation;
        var model = Instantiate(prefab, new Vector3(0f, -1000f, 0f), look);
        SetLayer(model, ModelIconLayer);
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Destroy(model); return null; }
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);

        // 横長の画像(料理の縦横の比のまま)。横 ModelIconSize ピクセル
        int w = ModelIconSize;
        int h = Mathf.Clamp(Mathf.RoundToInt(w * b.size.y / Mathf.Max(0.01f, b.size.x)), 16, ModelIconSize);
        var camGo = new GameObject("DishIconCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.aspect = (float)w / h;
        cam.orthographicSize = Mathf.Max(b.extents.y, b.extents.x / cam.aspect, 0.01f) * 1.05f;
        cam.cullingMask = 1 << ModelIconLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = b.size.z + 20f;
        cam.transform.position = new Vector3(b.center.x, b.center.y, b.min.z - 10f);
        cam.transform.rotation = Quaternion.identity;

        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 8);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply(true);
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Destroy(camGo);
        Destroy(model);

        if (CountOpaque(tex) == 0)
        {
            Debug.LogWarning($"[Shop2D] 料理 {menuName} のモデルを撮影したが何も写らなかったので、メモには献立のマークを出す");
            Destroy(tex);
            return null;
        }
        var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        dishIcons[menuName] = sprite;
        return sprite;
    }
}
