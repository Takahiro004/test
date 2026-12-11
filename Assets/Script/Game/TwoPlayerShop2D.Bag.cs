using System.Collections.Generic;
using UnityEngine;

// レジ袋・金額・袋の外の商品を消す(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
public partial class TwoPlayerShop2D
{
    // レジ袋(左右のふち + 底 + 背景 + 合計の表示)。
    // 見た目は4枚の重なり: 一番奥に袋の絵(back。bagSprite)・袋の中の商品(当たり判定の中)・ふちの絵(outline。bagOutlineSprite。描く順番 899)・
    // 一番手前に薄い袋の絵(front。bagFrontSprite。乗算にできる)。ふちの絵は手前の絵と同じ大きさ・ずらし(bagFrontScale / bagFrontOffset)で置く
    class Bag
    {
        public Transform root;
        public Rigidbody2D body;   // 揺らすとき用(Kinematic。動かすと中の商品を押す)
        public Transform back, left, right, bottom;
        public Transform front;        // 手前の薄い袋の絵(商品より手前。当たり判定なし)
        public Transform outline;      // ふちの絵(商品より手前・手前の薄い袋の絵より奥)
        public TextMesh totalLabel;
        public bool torn;              // 最後に持ち上げたとき破れた(TwoPlayerShop2D.Weight.cs)
        public BagLook look;           // 3Dモデル・伸び・裂けるアニメーション(TwoPlayerShop2D.BagModel.cs)
    }

    readonly Dictionary<GameObject, float> stoppedTime = new Dictionary<GameObject, float>();   // 袋の外で止まっている時間
    float appliedBagX, appliedBagWidth, appliedBagHeight, appliedBagWall, appliedBagFloorY, appliedBagOuter;
    Vector2 appliedBagHitSize, appliedBagHitOffset;

    // ---------- レジ袋 ----------

    Bag CreateBag(Player p)
    {
        var root = new GameObject($"Bag_{p.name}");
        root.layer = p.layer;
        var bag = new Bag { root = root.transform };
        bag.body = root.AddComponent<Rigidbody2D>();
        bag.body.bodyType = RigidbodyType2D.Kinematic;

        // 背景(商品より奥。当たり判定なし)
        bag.back = MakeBagPart("Back", root.transform, p.layer, new Color(bagColor.r, bagColor.g, bagColor.b, bagColor.a * 0.25f), -20, false);
        // ふちと底(商品がぶつかって積み重なる)
        // 見た目(Bag Frame Visible で出す)は、手前の袋の画像(900)より手前・持ち運び中の商品(999)より奥
        bag.left = MakeBagPart("Left", root.transform, p.layer, bagFrameColor, 950, true);
        bag.right = MakeBagPart("Right", root.transform, p.layer, bagFrameColor, 950, true);
        bag.bottom = MakeBagPart("Bottom", root.transform, p.layer, bagFrameColor, 950, true);

        if (bagSprite != null)
        {
            // 袋の画像を背景に使い、ふちと底は見えない壁にする
            var backSr = bag.back.GetComponent<SpriteRenderer>();
            backSr.sprite = bagSprite;
            backSr.color = Color.white;
            foreach (var wall in new[] { bag.left, bag.right, bag.bottom })
                wall.GetComponent<SpriteRenderer>().enabled = false;
        }

        // 手前の薄い袋の絵(袋の中の商品より手前・持ち運び中の商品(999)より奥。絵は ApplyBagFrameVisibility で毎フレーム入れる)
        bag.front = MakeBagPart("Front", root.transform, p.layer, bagFrontColor, BagFrontOrder, false);
        bag.front.GetComponent<SpriteRenderer>().enabled = false;
        bag.outline = MakeBagPart("Outline", root.transform, p.layer, Color.white, BagFrontOrder - 1, false);
        bag.outline.GetComponent<SpriteRenderer>().enabled = false;

        bag.totalLabel = MakeText($"BagTotal_{p.name}", root.transform, p.layer, "¥0", Color.white, 1001);
        SetTextSize(bag.totalLabel, HudTextSize);
        BuildBagModel(p, bag);   // 袋の3Dモデル(TwoPlayerShop2D.BagModel.cs)
        return bag;
    }

    Transform MakeBagPart(string objName, Transform parent, int layer, Color color, int order, bool collider)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(parent);
        go.layer = layer;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = color;
        sr.sortingOrder = order;
        if (collider) go.AddComponent<BoxCollider2D>();
        return go.transform;
    }

    // Inspector の袋の位置・大きさを反映する(再生中に変えてもすぐ反映)
    void LayoutBags()
    {
        appliedBagX = bagX; appliedBagWidth = bagWidth; appliedBagHeight = bagHeight;
        appliedBagWall = bagWallThickness; appliedBagFloorY = BagFloorY; appliedBagOuter = bagWallOuterThickness; appliedBagOuterSlope = bagWallOuterSlope;
        appliedBagHitSize = bagHitSize; appliedBagHitOffset = bagHitOffset;

        float t = bagWallThickness;
        foreach (var p in new[] { p1, p2 })
        {
            var b = p.bag;
            if (b == null) continue;
            SetRect(b.back, bagX, BagFloorY + bagHeight / 2f, bagWidth, bagHeight);
            // 画像は大きさがまちまちなので、袋の幅・高さぴったりに引き伸ばす
            Vector2 backSize = b.back.GetComponent<SpriteRenderer>().sprite.bounds.size;
            b.back.localScale = new Vector3(bagWidth / Mathf.Max(backSize.x, 0.01f), bagHeight / Mathf.Max(backSize.y, 0.01f), 1f);
            // ふちと底(当たり判定)は、当たり判定だけのずらし・足し引き(Bag Hit Offset / Size)をした範囲に置く
            float hx = BagHitX, hy = BagHitFloorY, hw = BagHitWidth, hh = BagHitHeight;
            SetRect(b.left, hx - hw / 2f + t / 2f, hy + hh / 2f, t, hh);
            SetRect(b.right, hx + hw / 2f - t / 2f, hy + hh / 2f, t, hh);
            SetRect(b.bottom, hx, hy + t / 2f, hw, t);
            // 底の当たり判定だけ下へ厚くする(見た目はそのまま)。商品をたくさん積んでも底を突き抜けにくくする
            var bottomCol = b.bottom.GetComponent<BoxCollider2D>();
            if (bottomCol != null)
            {
                float extra = 0.8f / Mathf.Max(0.01f, t);   // 下へ 0.8 ぶん(ローカルの長さ)
                bottomCol.size = new Vector2(1f, 1f + extra);
                bottomCol.offset = new Vector2(0f, -extra / 2f);
            }
            // 左右のふちも、当たり判定だけ外側へ厚くする(見た目はそのまま)。
            // ふちは見た目どおりだと 0.3 と薄く、小さい商品(図形の商品など)を積むと、重さで押されてすり抜けることがあった
            float side = bagWallOuterThickness / Mathf.Max(0.01f, t);   // 外側へ厚くする分(ローカルの長さ)
            // bagWallOuterSlope: 同じ厚さの四角だと、てっぺんが広い台になって、落ちてきた商品がその上や袋の外側に乗って止まっていた
            // (画面の外へ落ちない・袋の外なのに金額が減らない)。厚くした分は、下は厚く・上は 0 の坂(三角)にする
            SetBagWallShape(b.left, -1f, side);
            SetBagWallShape(b.right, 1f, side);
            SetTextSize(b.totalLabel, HudTextSize);
            b.totalLabel.transform.position = new Vector3(bagX, BagFloorY + bagHeight + 0.2f + HudTextSize * 4f, 0f);
            LayoutBagModel(b);
        }
    }

    bool appliedBagOuterSlope = true;
    // 袋の左右のふちの当たり判定の形。dir = 外側の向き(左 -1 / 右 1)、side = 外側へ厚くする分(ふちのローカルの長さ。ふちの太さが 1)
    void SetBagWallShape(Transform wall, float dir, float side)
    {
        var box = wall.GetComponent<BoxCollider2D>();
        var slope = wall.GetComponent<PolygonCollider2D>();
        if (!bagWallOuterSlope || side <= 0f)
        {
            if (slope != null) slope.enabled = false;
            if (box != null) { box.size = new Vector2(1f + side, 1f); box.offset = new Vector2(dir * side / 2f, 0f); }
            return;
        }
        if (box != null) { box.size = Vector2.one; box.offset = Vector2.zero; }   // ふちは見た目の太さ
        if (slope == null) slope = wall.gameObject.AddComponent<PolygonCollider2D>();
        slope.enabled = true;
        // 外側の三角: 下は side の厚さ、てっぺんで 0(ふちの外側の面から外へ)
        slope.points = new[] { new Vector2(dir * 0.5f, -0.5f), new Vector2(dir * (0.5f + side), -0.5f), new Vector2(dir * 0.5f, 0.5f) };
    }

    static void SetRect(Transform tr, float cx, float cy, float w, float h)
    {
        tr.position = new Vector3(cx, cy, 0f);
        tr.localScale = new Vector3(w, h, 1f);
    }

    // 袋の上の合計金額の表示の ON/OFF(エントリー画面のときも、ゲーム中と同じにする。Update から毎フレーム)
    void ApplyBagTotalVisibility()
    {
        foreach (var p in new[] { p1, p2 })
            if (p != null && p.bag != null) p.bag.totalLabel.gameObject.SetActive(showBagTotal);
    }

    const int BagFrontOrder = 900;   // 手前の袋の絵の描く順番(落とした商品は 1, 2, 3…・持ち運び中は 999)

    // 当たり判定の袋(左右のふち・底)の見た目の ON/OFF と色(Bag Frame Visible / Bag Frame Color)・手前の袋の絵
    // (Update から毎フレーム。当たり判定はそのまま)。袋の画像があっても重ねて出すので、画像と商品が入る範囲を合わせるのに使える
    void ApplyBagFrameVisibility()
    {
        foreach (var p in new[] { p1, p2 })
        {
            if (p == null || p.bag == null) continue;
            ApplyBagBack(p.bag);
            ApplyBagFront(p.bag);
            bool show = bagFrameVisible;
            foreach (var wall in new[] { p.bag.left, p.bag.right, p.bag.bottom })
            {
                var sr = wall.GetComponent<SpriteRenderer>();
                sr.enabled = show && !(wall == p.bag.bottom && p.bag.torn);   // 破れた底は出さない
                sr.color = bagFrameColor;
            }
        }
    }

    // 奥の袋の絵: Bag Sprite(無ければ仮の袋の薄い背景)を、袋の幅・高さぴったりに引き伸ばす。
    // 毎フレーム入れるので、再生中に画像を入れ替えてもすぐ反映する(前は再生を始めたときだけ読んでいた)
    void ApplyBagBack(Bag b)
    {
        if (b.look != null && b.look.holder != null) return;   // 3Dモデルのときは絵を出さない
        if (b.look != null && b.look.mesh != null) { ScaleBagMesh(b.look.meshTransform, bagSpriteScale, bagSpriteOffset); return; }   // 網目になったあとは網目の大きさ
        var sr = b.back.GetComponent<SpriteRenderer>();
        sr.sprite = bagSprite != null ? bagSprite : GetSquareSprite();
        sr.color = bagSprite != null ? Color.white : new Color(bagColor.r, bagColor.g, bagColor.b, bagColor.a * 0.25f);
        // 画像の大きさ・ずらしは画像のときだけ。仮の袋の薄い背景は袋の大きさぴったり
        // (前は仮の背景にも Bag Sprite Scale がかかり、画面いっぱいに広がって白いモヤに見えた)
        if (bagSprite != null) PlaceBagSprite(b.back, sr.sprite, bagSpriteScale, bagSpriteOffset);
        else PlaceBagSprite(b.back, sr.sprite, Vector2.one, Vector2.zero);
    }

    // 袋の絵を、袋の幅・高さ x scale(X 横・Y 縦)に引き伸ばす。底(机の上)はそろえたまま、横は真ん中から広がる。
    // さらに offset(X 右・Y 上)だけずらす(絵だけ。当たり判定は動かない)
    void PlaceBagSprite(Transform tr, Sprite sprite, Vector2 scale, Vector2 offset)
    {
        Vector2 size = sprite.bounds.size;
        float w = bagWidth * Mathf.Max(0.01f, scale.x), h = bagHeight * Mathf.Max(0.01f, scale.y);
        tr.localPosition = new Vector3(bagX + offset.x, BagFloorY + h / 2f + offset.y, 0f);
        tr.localScale = new Vector3(w / Mathf.Max(size.x, 0.01f), h / Mathf.Max(size.y, 0.01f), 1f);
    }

    // 網目(伸びる・破れるときの袋の絵)も同じく、底の真ん中を中心に scale 倍して、offset だけずらす
    void ScaleBagMesh(Transform tr, Vector2 scale, Vector2 offset)
    {
        if (tr == null) return;
        float sx = Mathf.Max(0.01f, scale.x), sy = Mathf.Max(0.01f, scale.y);
        tr.localScale = new Vector3(sx, sy, 1f);
        tr.localPosition = new Vector3(bagX - bagX * sx + offset.x, BagFloorY - BagFloorY * sy + offset.y, 0f);
    }

    // 手前の薄い袋の絵: 奥の袋の絵と同じく、袋の幅・高さぴったりに引き伸ばす(再生中に絵・色を変えてもすぐ反映)。
    // 3Dモデルの袋のときと、伸びて網目になったあと(TwoPlayerShop2D.BagModel.cs)は、絵のほうは出さない
    void ApplyBagFront(Bag b)
    {
        ApplyBagOutline(b);
        var sr = b.front.GetComponent<SpriteRenderer>();
        if (b.look != null && b.look.frontMesh != null) ScaleBagMesh(b.look.frontMeshTransform, bagFrontScale, bagFrontOffset);
        bool meshed = b.look != null && (b.look.holder != null || b.look.mesh != null);
        // 乗算(Bag Front Multiply)なら、下の袋の絵・商品の色に、手前の絵の色を掛ける(しわの影が商品にも乗る)
        var mat = BagFrontMaterial(sr);
        if (sr.sharedMaterial != mat) sr.sharedMaterial = mat;
        if (b.look != null && b.look.frontMeshTransform != null)
        {
            var mr = b.look.frontMeshTransform.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != mat) mr.sharedMaterial = mat;
        }
        sr.enabled = bagFrontSprite != null && !meshed;
        if (!sr.enabled) return;
        sr.sprite = bagFrontSprite;
        sr.color = bagFrontColor;
        PlaceBagSprite(b.front, bagFrontSprite, bagFrontScale, bagFrontOffset);
    }

    // ふちの絵: 手前の薄い袋の絵と同じ大きさ・ずらしで置く(ふつうの描き方。再生中に絵を変えてもすぐ反映)
    void ApplyBagOutline(Bag b)
    {
        if (b.outline == null) return;
        var sr = b.outline.GetComponent<SpriteRenderer>();
        if (b.look != null && b.look.outlineMesh != null) ScaleBagMesh(b.look.outlineMeshTransform, bagFrontScale, bagFrontOffset);
        bool meshed = b.look != null && (b.look.holder != null || b.look.mesh != null);
        sr.enabled = bagOutlineSprite != null && !meshed;
        if (!sr.enabled) return;
        sr.sprite = bagOutlineSprite;
        sr.color = Color.white;
        PlaceBagSprite(b.outline, bagOutlineSprite, bagFrontScale, bagFrontOffset);
    }

    // 手前の袋の絵のマテリアル: ふつう(絵の最初のマテリアル)か、乗算(Resources/SpriteMultiply.shader)
    static Material bagFrontNormalMaterial, bagFrontMultiplyMaterial;

    Material BagFrontMaterial(SpriteRenderer sr)
    {
        if (bagFrontNormalMaterial == null && sr.sharedMaterial != null && sr.sharedMaterial != bagFrontMultiplyMaterial)
            bagFrontNormalMaterial = sr.sharedMaterial;
        if (!bagFrontMultiply) return bagFrontNormalMaterial != null ? bagFrontNormalMaterial : sr.sharedMaterial;
        if (bagFrontMultiplyMaterial == null)
        {
            var shader = Resources.Load<Shader>("SpriteMultiply");
            if (shader == null)
            {
                Debug.LogWarning("[Shop2D] Resources/SpriteMultiply.shader が見つからないので、手前の袋の絵を乗算にできません");
                return sr.sharedMaterial;
            }
            bagFrontMultiplyMaterial = new Material(shader) { name = "BagFrontMultiply" };
        }
        bagFrontMultiplyMaterial.SetFloat("_Strength", Mathf.Max(0f, bagFrontMultiplyStrength));   // 再生中に変えてもすぐ反映
        return bagFrontMultiplyMaterial;
    }

    // 落とした商品の中心が袋の内側に入ったら、金額を出して合計に足す(1個につき1回だけ)
    void CheckBag(Player p)
    {
        float t = bagWallThickness;
        float left = BagHitX - BagHitWidth / 2f + t, right = BagHitX + BagHitWidth / 2f - t;   // 当たり判定の袋の内側
        float top = BagHitFloorY + BagHitHeight;

        for (int i = p.dropped.Count - 1; i >= 0; i--)
        {
            var go = p.dropped[i];
            if (go == null) { p.dropped.RemoveAt(i); continue; }

            Vector2 c = go.transform.position;
            if (bagZoneCount)
            {
                // 袋の幅の範囲(上へずっと伸びる)で、止まったら「入った」(袋の口より上に積んだ商品も入る。落ちている途中は数えない)
                var rb = go.GetComponent<Rigidbody2D>();
                bool still = rb == null || rb.linearVelocity.sqrMagnitude < 0.04f;
                zoneRest.TryGetValue(go, out float rest);
                rest = still && InBagZone(c, 0f) ? rest + Time.deltaTime : 0f;
                zoneRest[go] = rest;
                bool inside = InBagZone(c, 0f) && (rest >= bagZoneRestTime || (c.x >= left && c.x <= right && c.y <= top));
                if (!inside) continue;
            }
            // 袋の幅の中で、袋の口より下なら「入った」(底に少しめり込んでいても入ったことにする)
            else if (c.x < left || c.x > right || c.y > top) continue;

            p.dropped.RemoveAt(i);
            p.inBag.Add(go);
            stoppedTime.Remove(go);
            zoneRest.Remove(go);
            // 金額はいつも元の値段から(出たり入ったりしても、献立の倍が重ならないように)
            if (!basePriceOf.TryGetValue(go, out int basePrice)) { priceOf.TryGetValue(go, out basePrice); basePriceOf[go] = basePrice; }
            int price = BagPrice(p, basePrice);   // 献立が完成していたら倍(TwoPlayerShop2D.Menu.cs)
            priceOf[go] = price;          // こぼれたときに引く金額も、袋に入ったときの金額にする
            p.total += price;
            p.bag.totalLabel.text = $"¥{p.total}";
            if (showPricePopup) StartCoroutine(PricePopup(p, c, price, infoOf.TryGetValue(go, out var bagInfo) ? bagInfo.name : go.name));
            CheckMenuMission(p);          // 献立の食材がそろったか
            if (countedOnce.Add(go)) p.kickChargeCount++;   // キックのため(TwoPlayerShop2D.Kick.cs。同じ商品は1回だけ)

            lastEvent = $"{p.name}の袋に {go.name} が入った +¥{price}(合計 ¥{p.total})";
            Debug.Log($"[Shop2D] {lastEvent}");
        }

        // 袋の幅の範囲から出た商品は、金額を引いて「まだ入っていない」に戻す(また入れば足す)
        if (bagZoneCount)
            for (int i = p.inBag.Count - 1; i >= 0; i--)
            {
                var go = p.inBag[i];
                if (go == null) continue;
                Vector2 c = go.transform.position;
                if (InBagZone(c, bagZoneMargin)) continue;
                p.inBag.RemoveAt(i);
                p.dropped.Add(go);
                priceOf.TryGetValue(go, out int price);
                p.total -= price;
                p.bag.totalLabel.text = $"¥{p.total}";
                StartCoroutine(MinusPopup(p, price, c));
                lastEvent = $"{p.name}の {go.name} が袋の外へ出た -¥{price}(合計 ¥{p.total})";
                Debug.Log($"[Shop2D] {lastEvent}");
            }

        if (removeOutsideBag) RemoveOutsideBag(p);
        CheckFragile(p);   // 割れる商品(TwoPlayerShop2D.Fragile.cs)
    }

    readonly Dictionary<GameObject, float> zoneRest = new Dictionary<GameObject, float>();   // 袋の幅の範囲で止まっている秒数
    readonly Dictionary<GameObject, int> basePriceOf = new Dictionary<GameObject, int>();     // 献立の倍をかける前の値段
    readonly HashSet<GameObject> countedOnce = new HashSet<GameObject>();                      // 一度でも袋に入った商品(キックのため)

    // 袋の幅の範囲(袋の絵の幅。上へはずっと伸びる・下は袋の底まで)に入っているか。margin だけ外側までゆるす(出入りのガタガタ防ぎ)
    bool InBagZone(Vector2 c, float margin)
    {
        if (c.y < BagFloorY - 0.5f) return false;
        float cx = bagSprite != null ? bagX + bagSpriteOffset.x : BagHitX;
        float half = (bagSprite != null ? bagWidth * Mathf.Max(0.01f, bagSpriteScale.x) : BagHitWidth) / 2f + margin;
        return c.x >= cx - half && c.x <= cx + half;
    }

    // 袋の外に落ちた商品を消す
    //  - 床(机)に着いた商品(袋に入らなかったもの、袋からこぼれたもの)
    //  - removeOnlyOnDesk が OFF のときだけ: 袋に入らないまま、ふちや他の商品の上で止まった商品も消す
    //    (2026-12-01 プログラマー: 机に落ちる以外は消えなくていい → 初めは ON)
    // 袋からこぼれても合計は減らさない
    void RemoveOutsideBag(Player p)
    {
        for (int i = p.dropped.Count - 1; i >= 0; i--)
        {
            var go = p.dropped[i];
            // 袋の絵の幅の中にある商品は、当たり判定の袋からはみ出して机に触れていても消さない(removeKeepInBagLook)
            bool remove = TouchesFloor(go) && !(removeKeepInBagLook && InsideBagLook(go.transform.position));
            if (!remove && !removeOnlyOnDesk)
            {
                var rb = go.GetComponent<Rigidbody2D>();
                bool stopped = rb == null || rb.linearVelocity.sqrMagnitude < 0.01f;
                stoppedTime.TryGetValue(go, out float time);
                time = stopped ? time + Time.deltaTime : 0f;
                stoppedTime[go] = time;
                remove = time >= removeAfterStopTime;
            }
            if (!remove) continue;
            p.dropped.RemoveAt(i);
            RemoveProduct(p, go);
        }

        // 袋に入ったあと、袋から出て場外に落ちた商品(床に着いた / 下へ抜けた / removeOnlyOnDesk が OFF なら袋の左右の外で止まった)
        // → 消して、その金額を合計から引く。袋の上に積み上がっただけ(袋の幅の中)なら消さない
        float t = bagWallThickness;
        float left = BagHitX - BagHitWidth / 2f + t, right = BagHitX + BagHitWidth / 2f - t;   // 当たり判定の袋の内側
        for (int i = p.inBag.Count - 1; i >= 0; i--)
        {
            var go = p.inBag[i];
            if (go == null) { p.inBag.RemoveAt(i); continue; }

            Vector2 c = go.transform.position;
            bool outside = c.x < left || c.x > right;
            // 袋の幅の中にある商品は消さない(積み重なって底にめり込み、床に触れても、袋の中は袋の中)
            bool remove = (outside && TouchesFloor(go) && !(removeKeepInBagLook && InsideBagLook(c))) || c.y < floorY - 3f;
            if (!remove && !removeOnlyOnDesk)   // 袋の外で止まっただけでは消さない(机に落ちたら消す)
            {
                var rb = go.GetComponent<Rigidbody2D>();
                bool stopped = rb == null || rb.linearVelocity.sqrMagnitude < 0.01f;
                stoppedTime.TryGetValue(go, out float time);
                time = outside && stopped ? time + Time.deltaTime : 0f;
                stoppedTime[go] = time;
                remove = time >= removeAfterStopTime;
            }
            if (!remove) continue;

            p.inBag.RemoveAt(i);
            priceOf.TryGetValue(go, out int price);
            if (subtractSpilledFromTotal)
            {
                p.total -= price;
                p.bag.totalLabel.text = $"¥{p.total}";
                StartCoroutine(MinusPopup(p, price, (Vector2)go.transform.position));   // 合計金額の近く(出していなければ商品のそば)に赤で出す
            }
            RemoveProduct(p, go);
            lastEvent = $"{p.name}の {go.name} が袋から落ちた -¥{price}(合計 ¥{p.total})";
            Debug.Log($"[Shop2D] {lastEvent}");
        }
    }

    // 袋の絵(奥の袋の絵。大きさ Bag Sprite Scale・ずらし Bag Sprite Offset)の幅の中か。絵が無ければ当たり判定の袋の幅
    bool InsideBagLook(Vector2 c)
    {
        float cx = bagSprite != null ? bagX + bagSpriteOffset.x : BagHitX;
        float half = (bagSprite != null ? bagWidth * Mathf.Max(0.01f, bagSpriteScale.x) : BagHitWidth) / 2f;
        return c.x >= cx - half && c.x <= cx + half;
    }

    bool TouchesFloor(GameObject go)
    {
        foreach (var f in floors)
        {
            var floorCol = f.GetComponent<Collider2D>();
            if (floorCol == null || f.gameObject.layer != go.layer) continue;
            foreach (var c in go.GetComponentsInChildren<Collider2D>())
                if (c.IsTouching(floorCol)) return true;
        }
        return false;
    }

    void RemoveProduct(Player p, GameObject go)
    {
        lastEvent = $"{p.name}の {go.name} は袋の外に落ちたので消えた";
        Debug.Log($"[Shop2D] {lastEvent}");

        foreach (var c in go.GetComponentsInChildren<Collider2D>())
        {
            products.Remove(c);
            c.enabled = false;   // 消えている間に他の商品を支えない
        }
        originalColors.Remove(go);
        priceOf.Remove(go);
        infoOf.Remove(go);
        overloadTime.Remove(go);
        stoppedTime.Remove(go);
        StartCoroutine(ShrinkAndDestroy(go));
    }

    // 小さくなりながら消える
    System.Collections.IEnumerator ShrinkAndDestroy(GameObject go)
    {
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb != null) rb.simulated = false;
        Vector3 start = go.transform.localScale;
        const float duration = 0.25f;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            go.transform.localScale = start * (1f - time / duration);
            yield return null;
        }
        Destroy(go);
    }

    // 金額を表示して、上へ浮かびながら消える
    System.Collections.IEnumerator PricePopup(Player p, Vector2 pos, int price, string productName)
    {
        // 商品名(白)を金額(黄色)の上に出す
        var label = MakeText("PricePopup", null, p.layer, $"<color=#FFFFFF>{productName}</color>\n+¥{price}", new Color(1f, 0.95f, 0.3f), 1002);
        label.richText = true;
        SetTextSize(label, HudTextSize);
        var color = label.color;
        float time = 0f;
        while (time < pricePopupTime)
        {
            float k = time / pricePopupTime;
            label.transform.position = new Vector3(pos.x, pos.y + 1f + k, 0f);
            label.color = new Color(color.r, color.g, color.b, 1f - k);
            time += Time.deltaTime;
            yield return null;
        }
        Destroy(label.gameObject);
    }

    // 合計金額が減ったとき、「-¥金額」を合計金額のすぐ右に赤で出して、上へ浮かびながら消す(袋が揺れても一緒に動く)
    // 合計金額を出していないとき(Show Bag Total OFF)は、商品のそば(at。無ければ袋の口の上)に出す(「+¥」と同じように浮かんで消える)
    System.Collections.IEnumerator MinusPopup(Player p, int price, Vector2? at = null)
    {
        if (!showBagTotal)
        {
            Vector2 pos = at ?? new Vector2(bagX, BagFloorY + bagHeight);
            // 画面の外へ落ちた商品でも見えるように、画面の中に収める(カメラが上がった分も)
            Vector2 view = PlayerViewSize();
            float cy = CameraYOf(p);
            pos.x = Mathf.Clamp(pos.x, -view.x / 2f + 1.2f, view.x / 2f - 1.2f);
            pos.y = Mathf.Clamp(pos.y, cy - view.y / 2f + 1f, cy + view.y / 2f - 3f);
            var lbl = MakeText("MinusPopup", null, p.layer, $"-¥{price}", new Color(1f, 0.25f, 0.2f), 1002);
            SetTextSize(lbl, HudTextSize);
            var col = lbl.color;
            for (float time = 0f; time < pricePopupTime; time += Time.deltaTime)
            {
                float k = time / Mathf.Max(0.05f, pricePopupTime);
                lbl.transform.position = new Vector3(pos.x, pos.y + 1f + k, 0f);
                lbl.color = new Color(col.r, col.g, col.b, 1f - k);
                yield return null;
            }
            Destroy(lbl.gameObject);
            yield break;
        }
        var total = p.bag.totalLabel;
        var label = MakeText("MinusPopup", total.transform.parent, p.layer, $"-¥{price}", new Color(1f, 0.25f, 0.2f), 1002);
        SetTextSize(label, HudTextSize);
        label.anchor = TextAnchor.MiddleLeft;
        float x = showBagTotal ? total.GetComponent<MeshRenderer>().bounds.max.x + HudTextSize * 2f   // 合計金額の文字の右の端の少し右
                               : total.transform.position.x;                                         // 合計を出していないときは、その場所
        Vector3 start = new Vector3(x, total.transform.position.y, 0f) - total.transform.parent.position;   // 袋の中の位置
        var color = label.color;
        for (float time = 0f; time < pricePopupTime; time += Time.deltaTime)
        {
            float k = time / Mathf.Max(0.05f, pricePopupTime);
            label.transform.localPosition = start + Vector3.up * (k * HudTextSize * 6f);
            label.color = new Color(color.r, color.g, color.b, 1f - k);
            yield return null;
        }
        Destroy(label.gameObject);
    }

    // 合計金額・「+¥」・「X: キック」などの文字の大きさ(textScale で変える)
    float HudTextSize => 0.08f * Mathf.Max(0.1f, textScale);

    // ---------- 文字(フォント) ----------
    // ゲーム中の文字は全部 MakeText で作る。フォントは Inspector の Text Font(空なら Unity の標準フォント)。
    // 文字は「元の絵」を引き伸ばして表示するので、元の絵を textResolution 倍の大きさで作って、ぼやけにくくしている。
    // 文字の大きさは characterSize に直接入れず、SetTextSize で入れる(元の絵の大きさが変わっても、見た目の大きさが同じになる)
    static int labelFontSize = 64;
    static bool textShadowsOn;   // 文字に影を付けるか(Inspector の Text Shadow。AddTextShadow は TwoPlayerShop2D.Result.cs)

    // 再生を始めたときに呼ぶ(フォントと解像度を決める)
    void ApplyTextFont()
    {
        labelFont = textFont != null ? textFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        labelFontSize = 64 * Mathf.Clamp(textResolution, 1, 4);
        textShadowsOn = textShadow;
    }

    // 文字の大きさを入れる(size は前と同じ意味。元の絵の大きさ 64 のときの characterSize)
    static void SetTextSize(TextMesh tm, float size)
    {
        tm.characterSize = size * 64f / Mathf.Max(1, tm.fontSize);
    }

    static TextMesh MakeText(string objName, Transform parent, int layer, string text, Color color, int order)
    {
        if (labelFont == null) labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var go = new GameObject(objName);
        if (parent != null) go.transform.SetParent(parent);
        go.layer = layer;
        var tm = go.AddComponent<TextMesh>();
        tm.font = labelFont;
        tm.text = text;
        tm.color = color;
        tm.fontSize = labelFontSize;
        SetTextSize(tm, 0.08f);
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        var mr = go.GetComponent<MeshRenderer>();
        mr.material = labelFont.material;
        mr.sortingOrder = order;
        return tm;
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
    }
}
