using System.Collections.Generic;
using UnityEngine;

// 献立の食材に手をかざしたときの、商品の形に沿った黄色い光(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Hover Highlight)
// 棚の画面で、プレイヤーの手(カーソル)が献立の食材の商品の上に来たら:
//  - 棚の画面: 商品そのものを少し大きくした黄色い影(3Dモデルはモデルの写し・絵は同じ絵を1色で塗ったもの)を、商品の子にして後ろに重ねる
//    (ふちが黄色く見える。傾いても・流れても、ずれない。1P・2P それぞれ。ゆっくり明るさが揺れる。太さは Menu Hover Outline Width)
//  - その人の袋の画面: 下の帯の、その食材のシルエット(アイコン)の後ろにも、同じく形に沿った光を出す
// 手が離れたら消える。どの商品に手をかざしているかは UpdatePriceTagHover(TwoPlayerShop2D.Products.cs)が hoveredBy に入れる
// 光の絵は、高額商品の形のオーラと同じ作り方(BuildHalo・MakeAuraHaloSprite。TwoPlayerShop2D.Aura.cs)。太さは Menu Hover Outline Width。
// 形の光が作れない商品(透明が読めない画像など)は、丸くぼやけた光にする
public partial class TwoPlayerShop2D
{
    readonly Dictionary<Sprite, Sprite> iconHalos = new Dictionary<Sprite, Sprite>();               // アイコンの絵ごとの形の光

    // LateUpdate から毎フレーム(UpdatePriceTagHover のあと)
    void UpdateMenuHover()
    {
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);   // ゆっくり明るさが揺れる
        var c = menuHoverColor;
        Color col = new Color(c.r, c.g, c.b, Mathf.Clamp01(c.a * pulse));
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var go = hoveredBy[i];
            int ing = -1;   // 献立の食材の何番目か(違えば -1)
            if (menuHoverHighlight && menuMission && p != null && go != null && currentMenu != null && currentMenu.ingredients != null
                && infoOf.TryGetValue(go, out var info))
                ing = System.Array.IndexOf(currentMenu.ingredients, info.name);

            // 棚の商品のふち: 商品そのものを少し大きくした黄色い影を、商品の子にして後ろに重ねる(傾いても・流れても、ずれない)
            UpdateShelfHoverOutline(i, ing >= 0 ? go : null, col);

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

    // 棚の商品のふち(1P・2P それぞれ。手をかざしている商品が変わったら作り直す)
    readonly GameObject[] shelfOutlineOf = new GameObject[2];   // どの商品に付けたか
    readonly GameObject[] shelfOutline = new GameObject[2];     // 付けたふち(商品の子)
    readonly List<Renderer>[] shelfOutlineRenderers = { new List<Renderer>(), new List<Renderer>() };

    void UpdateShelfHoverOutline(int i, GameObject go, Color col)
    {
        if (shelfOutlineOf[i] != go || (go != null && shelfOutline[i] == null))
        {
            if (shelfOutline[i] != null) Destroy(shelfOutline[i]);
            shelfOutline[i] = null;
            shelfOutlineRenderers[i].Clear();
            shelfOutlineOf[i] = go;
            if (go != null) shelfOutline[i] = MakeShelfOutline(go, shelfOutlineRenderers[i]);
        }
        if (shelfOutline[i] == null) return;
        // 色(明るさの揺れ)と描く順番(商品のすぐ後ろ)を毎フレーム合わせる
        var sr = go.GetComponent<SpriteRenderer>();
        int order = sr != null ? sr.sortingOrder - 1 : -1;
        foreach (var r in shelfOutlineRenderers[i])
        {
            if (r == null) continue;
            r.sortingOrder = order;
            if (r is SpriteRenderer s2) s2.color = col;
            else foreach (var m in r.materials) SetOutlineColor(m, col);
        }
    }

    // 商品のふちを作る: 3Dモデルはモデルの写し(色だけ黄色)、絵は同じ絵を1色で塗ったもの。
    // 形の真ん中を中心に (1 + 太さ) 倍に大きくして、商品の後ろ(奥)に置く
    GameObject MakeShelfOutline(GameObject go, List<Renderer> outRenderers)
    {
        float grow = 1f + Mathf.Max(0.01f, menuHoverOutlineWidth);
        var model = go.transform.Find("Model");
        if (model != null)
        {
            var clone = Instantiate(model.gameObject, go.transform);
            clone.name = "HoverOutline";
            // 当たり判定は持たせない(すぐ消す。商品の形の計算や、手をかざした判定に入らないように)
            foreach (var c in clone.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
            foreach (var c in clone.GetComponentsInChildren<Collider2D>()) DestroyImmediate(c);
            foreach (var a in clone.GetComponentsInChildren<Animator>()) DestroyImmediate(a);
            clone.transform.localPosition = model.localPosition;
            clone.transform.localRotation = model.localRotation;
            clone.transform.localScale = model.localScale * grow;
            // 見た目の範囲の真ん中が動かないようにずらす
            Bounds b0 = RendererBounds(model.gameObject), b1 = RendererBounds(clone);
            clone.transform.position += b0.center - b1.center;
            // 奥へ(商品の後ろに隠れるように)
            clone.transform.position += Vector3.forward * (b0.size.z * 0.6f + 0.05f);
            foreach (var r in clone.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;   // この写しだけのマテリアル
                for (int k = 0; k < mats.Length; k++)
                {
                    mats[k].renderQueue = 3000;
                    if (mats[k].HasProperty("_BaseMap")) mats[k].SetTexture("_BaseMap", null);
                    if (mats[k].HasProperty("_MainTex")) mats[k].SetTexture("_MainTex", null);
                    if (mats[k].HasProperty("_EmissionColor")) mats[k].EnableKeyword("_EMISSION");
                }
                r.materials = mats;
                SetLayer(r.gameObject, go.layer);
                outRenderers.Add(r);
            }
            return clone;
        }
        var src = go.GetComponent<SpriteRenderer>();
        if (src == null || src.sprite == null) return null;
        if (labelFont == null) labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var o = new GameObject("HoverOutline").AddComponent<SpriteRenderer>();
        o.transform.SetParent(go.transform, false);
        o.gameObject.layer = go.layer;
        o.sprite = src.sprite;
        o.flipX = src.flipX; o.flipY = src.flipY;
        // 絵の形だけ1色で塗る(文字と同じ描き方。献立のシルエットと同じ)
        o.sharedMaterial = new Material(labelFont.material.shader) { mainTexture = src.sprite.texture };
        o.transform.localScale = Vector3.one * grow;
        Vector3 c0 = src.sprite.bounds.center;
        o.transform.localPosition = c0 - c0 * grow + new Vector3(0f, 0f, 0.01f);   // 絵の真ん中が動かないように・少し奥へ
        outRenderers.Add(o);
        return o.gameObject;
    }

    // 手をかざした商品のふち(HoverOutline)の部品か(オーラなどの計算に入れない)
    static bool IsHoverOutline(Component c)
    {
        for (var tr = c.transform; tr != null; tr = tr.parent) if (tr.name == "HoverOutline") return true;
        return false;
    }

    static Bounds RendererBounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void SetOutlineColor(Material m, Color col)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 0.8f);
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
