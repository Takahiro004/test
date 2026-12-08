using System.Collections.Generic;
using UnityEngine;

// 商品1つぶんの設定(Inspector の「商品の一覧」の1行)
// 画像(sprite)か 3Dモデル(model)を入れると、仮の図形の代わりにそれが出る。両方空なら shape の図形(色はランクごと)
[System.Serializable]
public class ProductInfo
{
    [Tooltip("商品の名前(棚の値札に出る)")]
    public string name;
    [Tooltip("ランク(1〜5)。仮の図形の色がランクごとに変わる")]
    [Range(1, 5)] public int rank = 1;
    [Tooltip("金額(袋に入ったら合計に足される)")]
    public int price = 100;
    [Tooltip("献立の食材(必ず棚に並べる)")]
    public bool menuIngredient;
    [Tooltip("重さ(1が普通)。重い商品ほど、下の割れる商品に重さがかかる")]
    public float weight = 1f;
    [Tooltip("割れる商品(たまご など)。袋の中で上に重さが乗ると割れて消える")]
    public bool fragile;
    [Tooltip("割れる商品が割れる重さ(重さ 1 の商品が何個ぶん乗ったら割れるか)")]
    public float breakLoad = 3f;
    [Tooltip("画像も3Dモデルも無いときの、仮の図形の形(当たり判定も同じ形)")]
    public ProductShape shape = ProductShape.Square;
    [Tooltip("商品の画像。入れると図形の代わりに出て、当たり判定は画像の形になる")]
    public Sprite sprite;
    [Tooltip("この商品の大きさ(1で普通。1.5なら1.5倍、0.7なら7割)。画像・仮の図形に効き、当たり判定も一緒に変わる。3Dモデルを入れたときは使わない(Model Size を使う)")]
    public float size = 1f;
    [Tooltip("商品の3Dモデル(プレハブ)。入れると図形・画像の代わりに出る。当たり判定はモデルを囲む四角。暗く・黒く見えたらマテリアルを Unlit にする")]
    public GameObject model;
    [Tooltip("3Dモデルの向き(度)。正面がこちらを向かないときに変える")]
    public Vector3 modelRotation;
    [Tooltip("3Dモデルを入れたときの大きさ(1で普通。縦横の長いほうが普通の商品の大きさ)。3Dモデルを入れたときは、上の Size は使わない")]
    public float modelSize = 1f;

    public ProductInfo() { }
    public ProductInfo(string name, int rank, int price, bool menuIngredient, ProductShape shape)
    {
        this.name = name; this.rank = rank; this.price = price; this.menuIngredient = menuIngredient; this.shape = shape;
    }

    // 2026-10-27 にチームで決めた商品と値段(食材リスト.xlsx の60品 + カップ麺・長ネギ。値段の安い順)。献立の食材(★)は true
    // ランクは値段から決める(〜150: 1 / 〜300: 2 / 〜1,000: 3 / 〜5,000: 4 / それより上: 5。仮の図形の色に使う)
    public static ProductInfo[] Defaults()
    {
        (string name, int price, bool menu)[] table = {
            ("うどん", 50, false), ("にんじん", 100, true), ("じゃがいも", 100, true), ("やきそば", 100, false),
            ("ちくわ", 100, false), ("なっとう", 100, false), ("らむね", 100, false), ("いわし", 100, false),
            ("あいすばー", 100, false), ("めかぶ", 100, false),
            ("カップ麺", 100, false), ("長ネギ", 100, false), ("ぐみ", 120, false), ("おちゃ", 130, false),
            ("ばなな", 150, false), ("りんご", 150, false), ("むきえだまめ", 150, false), ("ぽてち", 150, false),
            ("ぱぷりか", 150, false), ("こーら", 180, false), ("すぱげてぃ", 200, true), ("ぶろっこりー", 200, true),
            ("ころっけ", 200, false), ("りんごじゅーす", 200, false), ("ちょこれーと", 200, false), ("もなか", 200, false),
            ("ぎゅうにゅう", 230, true), ("たまご", 250, true), ("べーこん", 250, true), ("しょうゆ", 250, true),
            ("ぽてとふらい", 250, false), ("さんま", 300, false), ("つみれ", 300, false), ("めんつゆ", 350, true),
            ("ぎょうざ", 350, false), ("からあげ", 400, false), ("とんかつ", 400, false), ("てばさき", 400, false),
            ("ぷりんあらもーど", 400, false), ("ばたー", 450, true), ("ゆでえび", 500, true), ("ろーす", 500, false),
            ("おりーぶおいる", 600, true), ("うめぼし", 600, false), ("ぎゅうにく", 1500, true), ("らむにく", 1500, false),
            ("もどりがつお", 1500, false), ("まぐろ", 2000, true), ("かるび", 2000, false), ("ぶどう", 2000, false),
            ("ねぎたんしお", 2500, false), ("すいか", 2500, false), ("さくらんぼ", 3000, false), ("ふるーつもり", 3000, false),
            ("ずわいかに", 10000, true), ("たい", 10000, true), ("ひらめ", 10000, true), ("ろーすとびーふ", 12000, false),
            ("いちぼ", 15000, false), ("いせえび", 15000, false), ("きゃびあ", 20000, false), ("なまはむ", 30000, false),
        };
        var shapes = (ProductShape[])System.Enum.GetValues(typeof(ProductShape));
        var list = new ProductInfo[table.Length];
        for (int i = 0; i < table.Length; i++)   // 仮の図形は、見分けやすいように順番に変える
        {
            int p = table[i].price;
            int rank = p <= 150 ? 1 : p <= 300 ? 2 : p <= 1000 ? 3 : p <= 5000 ? 4 : 5;
            list[i] = new ProductInfo(table[i].name, rank, p, table[i].menu, shapes[i % shapes.Length]);
        }
        foreach (var p in list)   // 割れる商品(仮。ほかにも割れるものがあれば一覧で Fragile を付ける)
            if (p.name == "たまご") p.fragile = true;
        return list;
    }
}

// 商品の一覧から棚の商品を作る・3Dモデルの商品(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「商品の一覧」)
public partial class TwoPlayerShop2D
{
    // 棚の i 番目に置く商品。一覧が棚より短いときは最初から繰り返す
    // 一覧が空なら、前の設定(Product Shapes / Sprites / Prices)から作る
    ProductInfo ProductFor(int i)
    {
        if (productList != null && productList.Length > 0) return productList[i % productList.Length];
        return new ProductInfo
        {
            name = $"Product_{i + 1}",
            price = productPrices != null && productPrices.Length > 0 ? productPrices[i % productPrices.Length] : 0,
            shape = productShapes != null && productShapes.Length > 0 ? productShapes[i % productShapes.Length] : ProductShape.Square,
            sprite = productSprites != null && productSprites.Length > 0 ? productSprites[i % productSprites.Length] : null,
        };
    }

    // 仮の図形の色(ランクごと。1 緑 → 5 紫)
    static Color RankColor(int rank)
    {
        switch (rank)
        {
            case 1: return new Color(0.4f, 0.85f, 0.45f);
            case 2: return new Color(0.95f, 0.9f, 0.3f);
            case 3: return new Color(1f, 0.6f, 0.2f);
            case 4: return new Color(0.95f, 0.3f, 0.3f);
            default: return new Color(0.75f, 0.4f, 0.95f);
        }
    }

    // 3Dモデルの商品: 親に当たり判定と、見えない SpriteRenderer(色・手前の順番の処理用)を付ける
    // 当たり判定は、モデルを画面の向き(手前から)見たときの輪郭。カメラは一方向だけなので、
    // モデルの頂点を画面の平面(x, y)に落として、それを全部包む形(凸包)を作り、点を減らして PolygonCollider2D にする。
    // へこんだ形は、へこみが埋まった形になる。モデルの頂点が読めないとき(ビルドで Read/Write が OFF など)は、囲む四角
    GameObject MakeModelProduct(string objName, Vector2 pos, ProductInfo info, int layer)
    {
        var go = new GameObject(objName);
        go.AddComponent<SpriteRenderer>();   // 絵は無し(ほかの処理が SpriteRenderer を使うので付けておく)

        var model = Instantiate(info.model, go.transform);
        model.name = "Model";
        // プレハブで回した向き・大きさは残す(前はここで上書きしていたので、プレハブを回しても変わらなかった)。
        // 一覧の Model Rotation は、プレハブの向きにさらに足す
        Quaternion prefabRotation = info.model.transform.localRotation;
        Vector3 prefabScale = info.model.transform.localScale;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(info.modelRotation) * prefabRotation;
        model.transform.localScale = prefabScale;

        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            // 大きさ: ふつうは縦横の長いほうが productSize になる大きさ(どのモデルも同じくらいの大きさ)。
            // Model Original Size が ON なら、もらったモデルの大きさのまま(x Model Unit Scale)。モデルどうしの大きさの違いが残る
            // 真ん中は親の位置に合わせる
            float k = modelOriginalSize ? Mathf.Max(0.0001f, modelUnitScale)
                                        : productSize / Mathf.Max(b.size.x, b.size.y, 0.01f);
            var outline = ModelOutline(info, model, b.center);   // 大きさ 1 のときの輪郭(真ん中が 0)
            model.transform.localScale = prefabScale * k;
            // 真ん中を親の位置に合わせ、奥行きは手前の面が z = 0 より少し奥になるようにする。
            // 3Dモデルは奥行きがあるので、そのままだと手前半分が z = 0 の絵(カーソルの手・文字など)より手前に出て、手の上に重なって見えた。
            // ただ奥へずらしただけだと、今度は z = 0 の背景の絵(棚・袋)の後ろに隠れて見えなくなる。
            // そこで、モデルも絵と同じ「描く順番(sortingOrder)」で手前・奥を決める(下の UseSpriteOrder と SyncModelOrder)
            Vector3 center = b.center * k;
            model.transform.localPosition = new Vector3(-center.x, -center.y, -center.z + b.extents.z * k + 0.05f);
            UseSpriteOrder(renderers);
            modelProducts.Add((go.GetComponent<SpriteRenderer>(), renderers));
            if (outline != null)
            {
                var pts = new Vector2[outline.Length];
                for (int i = 0; i < pts.Length; i++) pts[i] = outline[i] * k;
                go.AddComponent<PolygonCollider2D>().points = pts;   // 親には絵が無いので、Unity が勝手に形を作ることはない
            }
            else
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(b.size.x, b.size.y) * k;
            }
        }
        else
        {
            Debug.LogWarning($"[Shop2D] {info.name} の3Dモデルに見た目(Renderer)がありません");
            go.AddComponent<BoxCollider2D>().size = Vector2.one * productSize;
        }

        go.transform.position = pos;
        SetLayer(go, layer);
        return go;
    }

    // 3Dモデルの商品(親の SpriteRenderer と、モデルの見た目)。描く順番を親に合わせるため
    readonly List<(SpriteRenderer sr, Renderer[] renderers)> modelProducts = new List<(SpriteRenderer, Renderer[])>();

    // モデルを、絵(スプライト)と同じ並びで描くようにする。
    // ふつうの3Dモデル(不透明)は絵より先にまとめて描かれ、描く順番(sortingOrder)が効かない。
    // 描く順のグループを「透明」(3000)にすると、絵と一緒に sortingOrder の順で描かれる(見た目は不透明のまま)
    static void UseSpriteOrder(Renderer[] renderers)
    {
        foreach (var r in renderers)
            foreach (var m in r.materials)   // この商品だけのマテリアル(元のマテリアルは変えない)
                // 透明なマテリアル(Surface Type = Transparent。元の順番が 2500 以上)は、同じ商品の中で後に描く(3001)。
                // ふつうのマテリアルと同じ 3000 だと、透明な容器が中身より先に描かれて、中身が容器の手前に出て見えることがある
                m.renderQueue = m.renderQueue > 2500 ? 3001 : 3000;
    }

    // 毎フレーム: モデルの描く順番を、親の SpriteRenderer(持ち運び中 999・袋に落とした順 など)に合わせる
    void SyncModelOrder()
    {
        for (int i = modelProducts.Count - 1; i >= 0; i--)
        {
            var (sr, renderers) = modelProducts[i];
            if (sr == null) { modelProducts.RemoveAt(i); continue; }   // 消えた商品
            foreach (var r in renderers) if (r != null) r.sortingOrder = sr.sortingOrder;
        }
    }

    // 3Dモデルの、画面の向きから見た輪郭(大きさ 1 のとき。真ん中 center を 0 にした点)。
    // モデルと向きごとに1回だけ計算する。頂点が読めなければ null
    readonly Dictionary<string, Vector2[]> modelOutlineCache = new Dictionary<string, Vector2[]>();

    Vector2[] ModelOutline(ProductInfo info, GameObject model, Vector3 center)
    {
        string key = $"{info.model.GetInstanceID()}_{info.modelRotation}";
        if (modelOutlineCache.TryGetValue(key, out var cached)) return cached;

        // モデルは今、親(商品)の原点・大きさ 1 で置いてある。頂点を親の座標にして、画面の平面に落とす
        var points = new List<Vector2>();
        var parent = model.transform.parent;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            AddMeshPoints(mf.sharedMesh, mf.transform, parent, center, points);
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            AddMeshPoints(skin.sharedMesh, skin.transform, parent, center, points);

        Vector2[] result = null;
        if (points.Count >= 3)
        {
            var hull = ConvexHull(points);
            float size = 0.01f;
            foreach (var p in hull) size = Mathf.Max(size, Mathf.Abs(p.x) * 2f, Mathf.Abs(p.y) * 2f);
            // 点を減らす(画像の商品と同じ。上限を超えていたら、大まかさを少しずつ上げてやり直す)
            float eps = size * imageColliderDetail;
            var simple = hull;
            for (int n = 0; n < 20; n++)
            {
                simple = SimplifyClosed(hull, eps);
                if (simple.Length <= Mathf.Max(4, imageColliderMaxPoints)) break;
                eps *= 1.5f;
            }
            result = simple.Length >= 3 ? simple : hull;
        }
        else Debug.LogWarning($"[Shop2D] {info.name} の3Dモデルの頂点が読めないので、当たり判定は四角にした(モデルの Import Settings で Read/Write にチェック)");
        modelOutlineCache[key] = result;
        return result;
    }

    static void AddMeshPoints(Mesh mesh, Transform meshTransform, Transform parent, Vector3 center, List<Vector2> points)
    {
        if (mesh == null) return;
#if !UNITY_EDITOR
        if (!mesh.isReadable) return;   // ビルドしたゲームでは、Import Settings の Read/Write が ON のモデルだけ頂点が読める
#endif
        foreach (var v in mesh.vertices)
        {
            Vector3 local = parent.InverseTransformPoint(meshTransform.TransformPoint(v)) - center;
            points.Add(new Vector2(local.x, local.y));
        }
    }

    // 棚のマスに置く商品の設定(ランダム補充なら山札から引いたもの、そうでなければ一覧の順)
    ProductInfo SlotInfo(ShelfSlot slot)
    {
        if (slot.product >= 0 && productList != null && slot.product < productList.Length) return productList[slot.product];
        return ProductFor(slots.IndexOf(slot));
    }

    // 手をかざした商品にだけ値札を出す(priceTagOnHover。LateUpdate から毎フレーム)。
    // 棚の画面にカーソルがあるプレイヤー(1P・2P)の、カーソルの下にある棚の商品
    readonly HashSet<GameObject> hoveredProducts = new HashSet<GameObject>();
    readonly GameObject[] hoveredBy = new GameObject[2];   // 1P・2P それぞれが手をかざしている棚の商品(献立の食材の枠にも使う。TwoPlayerShop2D.MenuHover.cs)
    void UpdatePriceTagHover()
    {
        hoveredProducts.Clear();
        for (int i = 0; i < 2; i++)
        {
            hoveredBy[i] = null;
            var p = i == 0 ? p1 : p2;
            if (p == null || !p.inShop || p.held != null || InEntry) continue;
            var col = Physics2D.OverlapPoint(p.shopPos, 1 << layerShop);
            if (col != null && products.TryGetValue(col, out var go) && slotOf.ContainsKey(go))
            {
                hoveredBy[i] = go;
                if (priceTagOnHover) hoveredProducts.Add(go);
            }
        }
        foreach (var slot in slots)
        {
            if (slot.tag == null) continue;
            bool show = !priceTagOnHover || (slot.go != null && hoveredProducts.Contains(slot.go));
            if (slot.tag.gameObject.activeSelf != show) slot.tag.gameObject.SetActive(show);
        }
    }

    // 値札の描く順番: 棚の商品より手前(いちばん前)。手のカーソル(2900)・画面の枠(2800)よりは奥
    const int PriceTagOrder = 2700;

    // 棚の値札(商品の名前と金額)。マスごとに1つ作り、商品の上のあたりに出す(棚と一緒に流れる)
    void BuildPriceTags(Rect area)
    {
        if (!showPriceTags || shelfRoot == null) return;
        float cellW = area.width / ShelfColumns, cellH = area.height / ShelfRows;
        // 文字の大きさは Inspector の列の数(BaseColumns)のマスで決める(詰めて並べるときに1段に試す数を増やしても、小さくならないように)
        float size = Mathf.Min(area.width / BaseColumns, cellH);
        for (int i = 0; i < slots.Count; i++)
        {
            int section = i / ShelfCount, j = i % ShelfCount;   // どの棚の、何番目か
            if (section >= shelfSections.Count) break;
            float x = area.xMin + cellW * (j % ShelfColumns + 0.5f);
            float rowTop = area.yMax - cellH * (j / ShelfColumns);
            var tag = MakeText($"PriceTag{i + 1}", shelfSections[section], layerShop, "", priceTagFontColor, PriceTagOrder);
            float textSize = 0.012f * size * Mathf.Max(0.1f, priceTagSize);
            SetTextSize(tag, textSize);
            tag.anchor = TextAnchor.LowerCenter;   // 下のはしを商品のすぐ上に合わせる(PlaceTagNear)
            tag.alignment = TextAlignment.Center;
            Vector2 shift = ProductShift(j / ShelfColumns);   // 商品と一緒にずらす
            tag.transform.localPosition = new Vector3(x + shift.x, rowTop - 0.1f + shift.y, 0f);
            // 値札の上のはしの限界(文字の高さ2行ぶん下げた所に下のはしを置く = 上の段にかからない)
            slots[i].tagTop = rowTop - 0.1f + shift.y - textSize * 6.4f * 2.2f;
            // ふち(枠線): 同じ文字をふちの色で8方向に少しずらして、すぐ後ろ(PriceTagOrder - 1)に重ねる
            float d = textSize * 6.4f * priceTagBorderWidth;   // 1行の高さ ≒ 大きさ x 6.4
            slots[i].tagOutline = new TextMesh[d > 0f ? 8 : 0];
            for (int o = 0; o < slots[i].tagOutline.Length; o++)
            {
                float ang = o * Mathf.PI / 4f;
                var ol = MakeText("Outline", tag.transform, layerShop, "", priceTagBorderColor, PriceTagOrder - 1);
                SetTextSize(ol, textSize);
                ol.anchor = TextAnchor.LowerCenter;
                ol.alignment = TextAlignment.Center;
                ol.transform.localPosition = new Vector3(Mathf.Cos(ang) * d, Mathf.Sin(ang) * d, 0.001f);
                slots[i].tagOutline[o] = ol;
            }
            slots[i].tag = tag;
            SetSlotTag(slots[i]);
            if (slots[i].go != null) PlaceTagNear(slots[i].go, slots[i]);
        }
    }

    // 値札を、今そのマスにある商品にする(空きなら消す)
    void SetSlotTag(ShelfSlot slot)
    {
        if (slot.tag == null) return;
        string text = "";
        if (slot.go != null)
        {
            var info = SlotInfo(slot);
            text = priceTagWithName ? $"{info.name}\n¥{info.price:N0}" : $"¥{info.price:N0}";   // 2026-11-27 プログラマー: 名前と金額
        }
        slot.tag.text = text;
        slot.tag.color = priceTagFontColor;   // 文字の色は Inspector で調整・黒いふち(2026-11-27 プログラマー)
        if (slot.tagOutline != null)
            foreach (var ol in slot.tagOutline) if (ol != null) { ol.text = text; ol.color = priceTagBorderColor; }
    }

    // ---------- 画像の商品の当たり判定 ----------
    // Unity が画像から自動で作る形は、細かい画像(すぱげてぃ など)だと点が何百にもなり、
    // 積み重なると物理の計算がとても重くなる。点の数を imageColliderMaxPoints 以下に減らした形を使う(画像ごとに1回だけ計算)
    readonly Dictionary<Sprite, Vector2[]> outlineCache = new Dictionary<Sprite, Vector2[]>();

    Vector2[] SimpleOutline(Sprite sprite)
    {
        if (outlineCache.TryGetValue(sprite, out var cached)) return cached;

        // 画像の形(Physics Shape)。いちばん大きいかたまりを使う
        var all = new List<Vector2>();
        List<Vector2> best = null;
        float bestArea = 0f, totalArea = 0f;
        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            var path = new List<Vector2>();
            sprite.GetPhysicsShape(i, path);
            all.AddRange(path);
            float area = Mathf.Abs(PolygonArea(path));
            totalArea += area;
            if (area > bestArea) { bestArea = area; best = path; }
        }

        Vector2[] result;
        // 形が無い・小さいかたまりに分かれている(細い麺など)ときは、全部を包む形(凸包)にする
        if (best == null || best.Count < 3 || bestArea < totalArea * 0.5f)
        {
            if (all.Count < 3) all.AddRange(sprite.vertices);
            result = ConvexHull(all);
        }
        else result = best.ToArray();

        // 点を減らす(上限を超えていたら、大まかさを少しずつ上げてやり直す)
        float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        float eps = size * imageColliderDetail;
        var simple = result;
        for (int n = 0; n < 20; n++)
        {
            simple = SimplifyClosed(result, eps);
            if (simple.Length <= Mathf.Max(4, imageColliderMaxPoints)) break;
            eps *= 1.5f;
        }
        if (simple.Length < 3) simple = ConvexHull(new List<Vector2>(result));
        outlineCache[sprite] = simple;
        return simple;
    }

    static float PolygonArea(List<Vector2> pts)
    {
        float a = 0f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 p = pts[i], q = pts[(i + 1) % pts.Count];
            a += p.x * q.y - q.x * p.y;
        }
        return a / 2f;
    }

    // 点を全部包む、いちばん小さい凸の形
    static Vector2[] ConvexHull(List<Vector2> pts)
    {
        pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        var hull = new List<Vector2>();
        for (int pass = 0; pass < 2; pass++)   // 下側 → 上側
        {
            int start = hull.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pass == 0 ? pts[i] : pts[pts.Count - 1 - i];
                while (hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return hull.ToArray();
    }

    static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

    // 閉じた形の点を減らす(形からのずれが eps 以下の点を消す。ダグラス・ポイカー法)
    static Vector2[] SimplifyClosed(Vector2[] pts, float eps)
    {
        if (pts.Length <= 4) return pts;
        // いちばん離れた2点で2本の線に分けて、それぞれ減らす
        int far = 0;
        float farDist = 0f;
        for (int i = 1; i < pts.Length; i++)
        {
            float d = (pts[i] - pts[0]).sqrMagnitude;
            if (d > farDist) { farDist = d; far = i; }
        }
        var keep = new bool[pts.Length];
        keep[0] = keep[far] = true;
        Mark(pts, 0, far, eps, keep);
        Mark(pts, far, pts.Length, eps, keep);   // pts.Length は 0 番に戻る
        var list = new List<Vector2>();
        for (int i = 0; i < pts.Length; i++) if (keep[i]) list.Add(pts[i]);
        return list.ToArray();
    }

    static void Mark(Vector2[] pts, int from, int to, float eps, bool[] keep)
    {
        if (to - from < 2) return;
        Vector2 a = pts[from], b = pts[to % pts.Length];
        int idx = -1;
        float max = eps;
        for (int i = from + 1; i < to; i++)
        {
            float d = DistanceToSegment(pts[i], a, b);
            if (d > max) { max = d; idx = i; }
        }
        if (idx < 0) return;
        keep[idx] = true;
        Mark(pts, from, idx, eps, keep);
        Mark(pts, idx, to, eps, keep);
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
