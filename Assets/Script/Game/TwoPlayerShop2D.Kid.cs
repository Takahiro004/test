using System.Collections;
using UnityEngine;

// おじゃまキッズ(妨害。TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「おじゃまキッズ」)
// 試合中、残り時間が kidTimes の秒数になったら、小さい子どもが出てきて、2人の袋に勝手に商品を1つずつ入れていく。
// どちらから来るかは kidRandomSide ならランダム(来る前の知らせ TwoPlayerShop2D.Approach.cs を出すときに決める)。右から来るとき:
//  1. 2P の画面: 右のふちから出てきて、左へ歩いて抜ける(棚へ向かう)
//  2. 棚の画面: 棚に今並んでいる商品からランダムに1つ選び(棚が空なら、真ん中で補充されるまで待つ)、その所まで歩いて取り(棚から無くなり、補充される。頭の上に持つ)、右へ戻る(2P の画面へ)
//  3. 2P の画面: 左から出てきて、袋の上のランダムな位置まで歩き、商品を袋へ落とし、左へ戻る
//  4. 棚の画面: 右から左へ横切りながら、棚の商品をもう1つ同じように取る
//  5. 1P の画面: 右から袋の上のランダムな位置まで歩き、立ち止まって商品を袋へ落とし、左へ抜ける
//  左から来るときは、左右と 1P・2P を入れかえた同じ道順(1P の画面の左のふちから出てくる)
//  - 入れる商品は、棚に今並んでいる商品からランダム(棚が空なら商品の一覧の全部から)。落とした商品は、ふつうに落とした商品と同じ(袋に入ったら金額・重さに数える)
//  - 子どもの絵は kidSprite(空なら自動生成の子ども)。色 kidColor・1つの画面を横切る秒数 kidCrossTime
//  - 大きさ・高さは画面ごと(どちらも画面の高さの割合):
//    棚の画面 = 棚全体が映っているので、全身(背 kidShopHeight・足を画面の下から kidShopBottom の高さに)
//    袋の画面 = 袋は近いので、大きく映って上半身だけ(背 kidBagHeight・頭のてっぺんを画面の下から kidBagHeadTop の高さに。脚は画面の下へはみ出す)
//  - タイムアップ・袋持ち上げが始まったら、途中でもやめる
public partial class TwoPlayerShop2D
{
    readonly System.Collections.Generic.HashSet<int> kidDone = new System.Collections.Generic.HashSet<int>();   // もう出た回(kidTimes の番号)
    bool kidRunning;
    static Sprite kidDefaultSprite;

    // 見え方の確認(kidPreview): 棚の画面(全身)と 1P・2P の画面(上半身)の真ん中に、子どもを止めて出す。
    // 大きさ・高さの欄を再生中に変えると、すぐ動く(子どもが出てくるのを待たなくていい)
    SpriteRenderer[] kidPreviews;

    void UpdateKidPreview()
    {
        bool show = kidPreview && p1 != null && p2 != null;
        if (!show)
        {
            if (kidPreviews != null) foreach (var k in kidPreviews) if (k != null) Destroy(k.gameObject);
            kidPreviews = null;
            return;
        }
        int[] layers = { layerShop, p1.layer, p2.layer };
        if (kidPreviews == null)
        {
            kidPreviews = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++) kidPreviews[i] = MakeKid();
        }
        for (int i = 0; i < 3; i++)
        {
            var k = kidPreviews[i];
            SetLayer(k.gameObject, layers[i]);
            k.sortingOrder = layers[i] == layerShop ? 1500 : 1800;
            KidFrame(k, false);   // 歩くコマ(動いて見える)
            k.flipX = kidSpriteFacesRight;   // 左向き
            PlaceKid(k, null, layers[i], 0f, Time.time);
        }
    }

    // LateUpdate から毎フレーム
    void UpdateKid()
    {
        UpdateKidPreview();
        if (!kidEnabled || shooterOn || kidTimes == null || InEntry || timeLeft < 0f || IsTimeUp || kidRunning || p1 == null || p2 == null) return;
        for (int i = 0; i < kidTimes.Length; i++)
        {
            if (kidDone.Contains(i) || timeLeft > kidTimes[i]) continue;
            kidDone.Add(i);
            StartCoroutine(KidRun(KidPlannedDir(i)));   // 知らせを出した側から来る
            return;
        }
    }

    bool KidShouldStop => IsTimeUp || liftStarted;

    // dir = 1: 右から(2P の画面から)・-1: 左から(1P の画面から)
    IEnumerator KidRun(float dir = 1f)
    {
        float s = dir < 0f ? -1f : 1f;
        Player first = s > 0f ? p2 : p1, second = s > 0f ? p1 : p2;   // 最初に行く人・最後に行く人
        kidRunning = true;
        var kid = MakeKid();
        var carried = new GameObject("KidCarry").AddComponent<SpriteRenderer>();   // 頭の上に持っている商品
        carried.enabled = false;
        Vector2 pv = PlayerViewSize(), sv = ShopViewSize();
        float pEdge = pv.x / 2f + KidHeight(p1.layer) * 0.4f, sEdge = sv.x / 2f + KidHeight(layerShop) * 0.4f;   // 画面の外(子どもが見えなくなる所)

        // (右から来るとき。左から来るときは左右と 1P・2P が入れかわる)
        // 1. 2P の画面を右から左へ
        yield return KidMove(kid, carried, first.layer, s * pEdge, -s * pEdge, pv.x);
        // 2. 棚の画面: 棚に並んでいる商品からランダムに1つ選び、その商品の所まで行って取り、右へ戻る(棚が空なら補充を待つ)
        if (!KidShouldStop) yield return KidGetFromShelf(kid, carried, s * sEdge);
        if (!KidShouldStop) yield return KidMove(kid, carried, layerShop, kidX, s * sEdge, sv.x);
        // 3. 2P の画面: 左から袋の上のランダムな位置まで行って落とし、左へ戻る
        float drop2 = KidDropX();
        if (!KidShouldStop) yield return KidMove(kid, carried, first.layer, -s * pEdge, drop2, pv.x);
        if (!KidShouldStop) { KidDrop(first, carried); yield return KidPause(kid, carried); }
        if (!KidShouldStop) yield return KidMove(kid, carried, first.layer, drop2, -s * pEdge, pv.x);
        // 4. 棚の画面: 横切りながら、棚に並んでいる商品をもう1つ取る(棚が空なら補充を待つ)
        if (!KidShouldStop) yield return KidGetFromShelf(kid, carried, s * sEdge);
        if (!KidShouldStop) yield return KidMove(kid, carried, layerShop, kidX, -s * sEdge, sv.x);
        // 5. 1P の画面: 袋の上のランダムな位置まで行って落とし、左へ抜ける
        float drop1 = KidDropX();
        if (!KidShouldStop) yield return KidMove(kid, carried, second.layer, s * pEdge, drop1, pv.x);
        if (!KidShouldStop) { KidDrop(second, carried); yield return KidPause(kid, carried); }
        if (!KidShouldStop) yield return KidMove(kid, carried, second.layer, drop1, -s * pEdge, pv.x);

        Destroy(kid.gameObject);
        Destroy(carried.gameObject);
        kidCarry = null;
        kidRunning = false;
    }

    ProductInfo kidCarry;   // 頭の上に持っている商品
    float kidCarryAngle;    // その商品の向き(棚に置かれていた角度のまま。袋に入れるときもこの向き)
    float kidX;             // 棚の画面で、商品を取った所(KidGetFromShelf)

    // 棚の画面で商品を取る: 並んでいる商品からランダムに選んでその所まで歩き、取る。
    // 棚に何も無いときは、真ん中で待って(足踏みしながら)、補充された商品を取る。歩いている間に取られたら、選び直す
    IEnumerator KidGetFromShelf(SpriteRenderer kid, SpriteRenderer carried, float fromX)
    {
        Vector2 sv = ShopViewSize();
        float x = fromX;
        while (!KidShouldStop)
        {
            float target = KidPickShelfX();
            if (kidTarget == null)
            {
                // 棚が空: 真ん中まで行って、補充されるまで待つ
                if (Mathf.Abs(x) > 0.01f) { yield return KidMove(kid, carried, layerShop, x, 0f, sv.x); x = 0f; }
                for (float w = 0f; w < 0.2f && !KidShouldStop; w += Time.deltaTime)
                {
                    KidFrame(kid, true);   // 待っている間は正面(腕を上げて、まだかなという感じ)
                    PlaceKid(kid, carried, layerShop, x, Time.time * 0.4f);
                    yield return null;
                }
                continue;
            }
            yield return KidMove(kid, carried, layerShop, x, target, sv.x);
            x = target;
            if (KidShouldStop) break;
            if (kidTarget != null && slotOf.ContainsKey(kidTarget))
            {
                KidGrab(carried);
                kidX = x;
                yield return KidPause(kid, carried);
                yield break;
            }
            // 着く前に誰かに取られた: 選び直す
        }
        kidX = x;
    }

    // 袋の上のランダムな位置(袋の幅の内側)
    float KidDropX() => bagX + Random.Range(-0.35f, 0.35f) * bagWidth;

    // 取りに行く棚の商品(KidPickShelfX で選ぶ)
    GameObject kidTarget;

    // 棚に今並んでいる商品から、取りに行く1つをランダムに選び、その横の位置を返す(棚が空なら真ん中)。
    // 画面に全部映っていない商品・掴み合い中の商品・取られたばかりの商品は選ばない
    float KidPickShelfX()
    {
        var list = new System.Collections.Generic.List<GameObject>();
        foreach (var go in slotOf.Keys)
        {
            if (go == null || !go.activeInHierarchy || !CanGrabOnShelf(go)) continue;
            if (clash != null && clash.product == go) continue;
            if ((p1 != null && p1.lastTaken == go) || (p2 != null && p2.lastTaken == go)) continue;
            list.Add(go);
        }
        kidTarget = list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
        return kidTarget != null ? kidTarget.transform.position.x : 0f;
    }

    // 商品を取る: 選んだ棚の商品を棚から取って(その場所は補充される)、頭の上に持つ。
    // 選んだ商品が無くなっていたら(誰かが取った・棚が回った)、その時に並んでいる物から選び直す。棚が空なら全部の商品からランダム
    void KidGrab(SpriteRenderer carried)
    {
        if (kidTarget == null || !slotOf.ContainsKey(kidTarget)) KidPickShelfX();
        if (kidTarget != null && infoOf.TryGetValue(kidTarget, out var info))
        {
            kidCarry = info;
            kidCarryAngle = kidTarget.transform.eulerAngles.z;   // 棚に置かれていた角度を保つ
            TakeFromShelf(kidTarget);
        }
        else
        {
            kidCarry = RandomProduct();
            kidCarryAngle = shelfMessy ? Random.Range(-1f, 1f) * shelfMessyAngleMax : 0f;   // 棚の商品と同じく、ばらばらの向き
        }
        kidTarget = null;
        carried.sprite = ProductIconSprite(kidCarry);
        carried.enabled = carried.sprite != null;
    }

    // 棚の商品を取り除く(プレイヤーが取ったときと同じく、山札に戻して、その場所に補充する)
    void TakeFromShelf(GameObject go)
    {
        if (!slotOf.TryGetValue(go, out var slot)) return;
        ForgetShelfProduct(go);   // 棚の商品を消す(TwoPlayerShop2D.Shelf.cs)
        if (UseDeck) { ReturnCard(slot.product); slot.product = -1; }
        SetSlotTag(slot);
        if (refillShelf) StartCoroutine(RefillLater(slot, null));
    }

    // 持っている商品を、p の袋の、子どもの真下へ落とす
    void KidDrop(Player p, SpriteRenderer carried)
    {
        if (kidCarry != null) DropRandomProduct(p, kidCarry, carried.transform.position.x, kidCarryAngle);
        kidCarry = null;
        carried.enabled = false;
    }

    // 1つの画面の中を、fromX から toX へ歩く(画面の幅 width を Kid Cross Time 秒で歩く速さ)。歩く向きに絵の向きを合わせる
    IEnumerator KidMove(SpriteRenderer kid, SpriteRenderer carried, int layer, float fromX, float toX, float width)
    {
        SetLayer(kid.gameObject, layer);
        kid.sortingOrder = layer == layerShop ? 1500 : 1800;   // 袋の画面では袋・商品より手前
        SetLayer(carried.gameObject, layer);
        carried.sortingOrder = kid.sortingOrder + 1;
        bool left = toX < fromX;
        kid.flipX = left == kidSpriteFacesRight;   // 絵の向き(右向きの絵を左へ歩かせるときなど)は反転
        float time = Mathf.Max(0.05f, Mathf.Max(0.3f, kidCrossTime) * Mathf.Abs(toX - fromX) / Mathf.Max(0.1f, width + KidHeight(layer) * 0.8f));
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            if (KidShouldStop) yield break;
            KidFrame(kid, false);   // 歩くコマ
            PlaceKid(kid, carried, layer, Mathf.Lerp(fromX, toX, t / time), Time.time);
            // 足音の文字「タッ」が、歩く子どもについていく(Approach Kid Follow Words。TwoPlayerShop2D.Approach.cs)
            if (approachKidFollowWords)
            {
                kidStepTimer -= Time.deltaTime;
                if (kidStepTimer <= 0f)
                {
                    kidStepTimer = Mathf.Max(0.05f, approachKidWordInterval);
                    StartCoroutine(KidStepWord(kid, left, ++kidWordStep));
                }
            }
            yield return null;
        }
        PlaceKid(kid, carried, layer, toX, Time.time);
    }

    // 立ち止まる(Kid Pause Time 秒。その場で小さく弾む)
    IEnumerator KidPause(SpriteRenderer kid, SpriteRenderer carried)
    {
        float x = kid.transform.position.x;
        int layer = kid.gameObject.layer;
        for (float s = 0f; s < kidPauseTime; s += Time.deltaTime)
        {
            if (KidShouldStop) yield break;
            KidFrame(kid, true);    // 取る・入れるポーズ
            PlaceKid(kid, carried, layer, x, Time.time * 0.5f);
            yield return null;
        }
    }

    // 絵のコマを選ぶ: action なら取る・入れるポーズ、そうでなければ歩くコマ(kidWalkFps で順番に)
    void KidFrame(SpriteRenderer kid, bool action)
    {
        Sprite s = null;
        if (action && kidActionSprite != null) s = kidActionSprite;
        else if (kidWalkFrames != null && kidWalkFrames.Length > 0)
            s = kidWalkFrames[Mathf.FloorToInt(Time.time * Mathf.Max(0.1f, kidWalkFps)) % kidWalkFrames.Length];
        if (s == null) s = kidSprite != null ? kidSprite : GetKidSprite();
        kid.sprite = s;
    }

    // 歩く高さ: 袋の画面は袋の上のふちのすぐ上(+ Kid Walk Y)、棚の画面は Kid Shop Walk Y
    float KidY(int layer)
    {
        float h = KidHeight(layer);
        if (layer == layerShop)
        {
            float vy = ShopViewSize().y;
            return -vy / 2f + vy * kidShopBottom + h / 2f;                 // 足を画面の下から kidShopBottom の高さに
        }
        float py = PlayerViewSize().y;
        return -py / 2f + py * kidBagHeadTop - h / 2f + CameraYOfLayer(layer);   // 頭のてっぺんを kidBagHeadTop の高さに(脚は下へはみ出す。積み上げでカメラが上がった分も)
    }

    // 子どもの背(絵の縦の長さ。ゲームの長さ): 棚の画面は全身が映る大きさ・袋の画面は近くて大きい
    float KidHeight(int layer)
        => layer == layerShop ? ShopViewSize().y * Mathf.Max(0.05f, kidShopHeight)
                              : PlayerViewSize().y * Mathf.Max(0.05f, kidBagHeight);

    // 子どもを置く(歩いて上下に弾む・少し左右に揺れる)。持っている商品は頭の上
    void PlaceKid(SpriteRenderer kid, SpriteRenderer carried, int layer, float x, float t)
    {
        float h = KidHeight(layer);
        float y = KidY(layer);
        float bob = Mathf.Abs(Mathf.Sin(t * 10f)) * h * 0.06f;
        kid.transform.position = new Vector3(x, y + bob, 0f);
        kid.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 10f) * 5f);
        float s = h / Mathf.Max(0.01f, kid.sprite.bounds.size.y);
        kid.transform.localScale = new Vector3(s, s, 1f);
        kid.color = kidColor;
        if (carried != null && carried.enabled && carried.sprite != null)
        {
            float cs = h * 0.45f / Mathf.Max(0.01f, Mathf.Max(carried.sprite.bounds.size.x, carried.sprite.bounds.size.y));
            carried.transform.localScale = new Vector3(cs, cs, 1f);
            carried.transform.position = new Vector3(x, y + bob + h * 0.65f, 0f);
            carried.transform.rotation = Quaternion.Euler(0f, 0f, kidCarryAngle);   // 棚に置かれていた角度のまま持つ
        }
    }

    SpriteRenderer MakeKid()
    {
        var sr = new GameObject("Kid").AddComponent<SpriteRenderer>();
        sr.sprite = kidSprite != null ? kidSprite : GetKidSprite();
        return sr;
    }

    ProductInfo RandomProduct()
    {
        if (productList == null || productList.Length == 0) return null;
        for (int tries = 0; tries < 20; tries++)
        {
            var info = productList[Random.Range(0, productList.Length)];
            if (info != null && !string.IsNullOrEmpty(info.name)) return info;
        }
        return null;
    }

    // 商品の小さな絵(頭の上に持つ用): 画像 → 3Dモデルを撮った絵 → 仮の図形
    Sprite ProductIconSprite(ProductInfo info)
    {
        if (info == null) return null;
        if (info.sprite != null) return info.sprite;
        if (info.model != null) { var s = ModelIconSprite(info); if (s != null) return s; }
        return GetShapeSprite(info.shape);
    }

    // p の袋の上(横の位置 x)から、商品を1つ落とす(info が null ならランダム)。ふつうに落とした商品と同じ扱い(袋に入ったら数える)
    void DropRandomProduct(Player p, ProductInfo info, float x, float angle = 0f)
    {
        if (p == null || p.bag == null) return;
        if (info == null) info = RandomProduct();
        if (info == null) return;
        Vector2 pos = new Vector2(x, BagFloorY + bagHeight + 1f + CameraFollowY);
        var go = info.model != null ? MakeModelProduct(info.name, pos, info, p.layer)
                                    : MakeSprite(info.name, pos, info.shape, RankColor(info.rank), p.layer, info.sprite);
        float scale = info.model != null ? info.modelSize : info.size;
        if (scale > 0f) go.transform.localScale *= scale;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);   // 子どもが持っていた向き
        // 袋に高く積んであるときは、山のてっぺんより上から落とす(前は袋の口の上の決まった高さに出したので、
        // 山の中に重なって出て、まわりの商品がはじけ飛んだ)
        float pileTop = float.MinValue;
        foreach (var o in p.inBag) if (o != null && ShapeRect(o, out Rect pr)) pileTop = Mathf.Max(pileTop, pr.yMax);
        foreach (var o in p.dropped) if (o != null && o != go && ShapeRect(o, out Rect dr)) pileTop = Mathf.Max(pileTop, dr.yMax);
        if (pileTop > float.MinValue && ShapeRect(go, out Rect gr) && gr.yMin < pileTop + 0.3f)
            go.transform.position += new Vector3(0f, pileTop + 0.3f - gr.yMin, 0f);
        SetLayer(go, p.layer);
        RegisterProduct(go);
        priceOf[go] = info.price;
        infoOf[go] = info;
        go.GetComponent<SpriteRenderer>().sortingOrder = ++dropOrder;
        foreach (var c in go.GetComponentsInChildren<Collider2D>()) c.isTrigger = false;
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb == null) rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = gravityScale;
        rb.linearVelocity = Vector2.zero;
        rb.freezeRotation = freezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.mass = weightAffectsPhysics ? Mathf.Max(0.01f, WeightOf(go)) : 1f;
        if (!p.dropped.Contains(go)) p.dropped.Add(go);
        lastEvent = $"おじゃまキッズが {p.name}の袋に {info.name} を入れた";
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    // 自動生成の子ども(白。頭・体・手足。kidColor をかける)
    static Sprite GetKidSprite()
    {
        if (kidDefaultSprite != null) return kidDefaultSprite;
        const int w = 64, h = 96;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x - 32f, dy = y - 74f;
                bool head = dx * dx + dy * dy <= 16f * 16f;                              // 頭
                bool body = x >= 18 && x <= 46 && y >= 26 && y <= 58;                     // 体
                bool armL = x >= 10 && x <= 18 && y >= 34 && y <= 54;                     // 腕
                bool armR = x >= 46 && x <= 54 && y >= 34 && y <= 54;
                bool legL = x >= 20 && x <= 30 && y >= 2 && y <= 28;                      // 脚
                bool legR = x >= 34 && x <= 44 && y >= 2 && y <= 28;
                px[y * w + x] = (head || body || armL || armR || legL || legR) ? Color.white : Color.clear;
            }
        tex.SetPixels(px);
        tex.Apply();
        kidDefaultSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
        return kidDefaultSprite;
    }
}
