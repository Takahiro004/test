using UnityEngine;

// 積み上げでカメラを上げる(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「積み上げでカメラを上げる」)
// 袋に積んだ商品(inBag)のてっぺんが、画面の stackCameraLine の高さ(画面の下を 0・上を 1)を超えたら、
// 超えた分だけその人の袋の画面のカメラを上げる(1P・2P 別々。stackCameraSpeed でゆっくり。山が低くなったら戻る)。
//  - 手のカーソル(自分の画面の高さ dropHeight)も、上げた分だけ一緒に上がるので、画面の中では同じ位置のまま。高い山の上から落とせる
//  - UI(献立の帯・キックのゲージ・「X: キック OK」・画面の枠)も、画面の中で同じ位置のまま(CameraYOf(p) を足して置く)
//  - 袋・机・積んだ商品・袋の上の合計金額は、上げた分だけ画面の下へ下がって見える
//  - 袋持ち上げターン(liftStarted)が始まったら、ゆっくり 0 に戻す(持ち上げのカメラの動き CameraFollowY を使う)
//  - stackCameraOnlyWhileAway(初め ON)なら、その人が棚で商品を選んでいる間だけ動かす(落とすたびに動くと気持ち悪いため)。
//    山の高さは止まっている商品だけで測り、下げるのは線より stackCameraDownMargin 以上低くなってから
//  - stackCameraLineVisible を ON にすると、線を画面に出す(確かめる用)
public partial class TwoPlayerShop2D
{
    // その人の袋の画面のカメラの高さ(持ち上げで上がった分 + 積み上げで上げた分)
    float CameraYOf(Player p) => CameraFollowY + (p != null ? p.stackShift : 0f);

    // レイヤーから(1P/2P の画面ならその人の高さ。棚の画面などは持ち上げの分だけ)
    float CameraYOfLayer(int layer)
        => p1 != null && layer == p1.layer ? CameraYOf(p1) : p2 != null && layer == p2.layer ? CameraYOf(p2) : CameraFollowY;

    const int StackColumns = 20;   // 山の高さを測るときに、袋の幅を分ける列の数
    readonly float[] stackColTop = new float[StackColumns], stackColSorted = new float[StackColumns];
    readonly System.Collections.Generic.Dictionary<GameObject, float> stackRestTime = new System.Collections.Generic.Dictionary<GameObject, float>();

    // 袋の絵(奥の袋の絵)の上のはしの高さ(ゲームの位置)。絵が無ければ当たり判定の袋の口
    float BagLookTop()
        => bagSprite != null ? BagFloorY + bagHeight * Mathf.Max(0.01f, bagSpriteScale.y) + bagSpriteOffset.y : BagHitFloorY + BagHitHeight;

    // LateUpdate から毎フレーム(カメラを合わせる FitPlayerCameras の前)
    void UpdateStackCamera()
    {
        Vector2 view = PlayerViewSize();
        float lineY = -view.y / 2f + view.y * Mathf.Clamp01(stackCameraLine);   // カメラを上げていないときの、線の高さ(ゲームの位置)
        // 線は、商品を持つカーソルの高さ(dropHeight)より stackCameraCursorGap(画面の高さの割合)以上は下にする
        // (線がカーソルに近いと、山のてっぺんが持った商品とぶつかって置けなかった)
        lineY = Mathf.Min(lineY, dropHeight - view.y * Mathf.Max(0f, stackCameraCursorGap));
        // stackCameraNearCursor(初め ON): 線は使わず、商品を持つカーソルの高さから stackCameraCursorGap だけ下を基準にする
        // (山のてっぺんがカーソルに近づいたら上げる = いつもカーソルの下に余裕がある)
        if (stackCameraNearCursor) lineY = dropHeight - view.y * Mathf.Max(0f, stackCameraCursorGap);
        if (stackRestTime.Count > 300) stackRestTime.Clear();   // 消えた商品を忘れる(数えなおすだけ)
        foreach (var p in new[] { p1, p2 })
        {
            if (p == null) continue;
            if (!stackCamera || liftStarted || InEntry) p.stackTarget = 0f;
            // 動かすのは、その人が棚で商品を選んでいる間だけ(袋の画面を操作している間は動かさない。落とすたびに動くと気持ち悪いため)
            else if (!stackCameraOnlyWhileAway || (p.inShop && p.held == null))
            {
                // 山の高さは、stackCameraRestTime 秒止まったままの商品だけで測る。
                // (袋に入ったことになるのは袋の口より下に来た瞬間なので、落ちている途中・跳ねている商品も inBag にある。
                //  それで測ると、積んでいないのに線を超えてカメラが動いた)
                // 袋の幅を細い列(StackColumns 本)に分けて、列ごとにいちばん高い所を測る(袋に入った商品と、袋の絵の中で止まっている商品)
                float leftTop = float.MinValue, rightTop = float.MinValue;
                float midX = BagHitX;
                float cx0 = bagSprite != null ? bagX + bagSpriteOffset.x : BagHitX;
                float bagW = bagSprite != null ? bagWidth * Mathf.Max(0.01f, bagSpriteScale.x) : BagHitWidth;
                for (int c = 0; c < StackColumns; c++) stackColTop[c] = float.MinValue;
                void Measure(GameObject go)
                {
                    var rb = go.GetComponent<Rigidbody2D>();
                    bool still = rb == null || rb.linearVelocity.sqrMagnitude < 0.04f;
                    stackRestTime.TryGetValue(go, out float rest);
                    rest = still ? rest + Time.deltaTime : 0f;
                    stackRestTime[go] = rest;
                    if (rest < stackCameraRestTime || !ShapeRect(go, out Rect r)) return;
                    if (r.center.x < midX) leftTop = Mathf.Max(leftTop, r.yMax); else rightTop = Mathf.Max(rightTop, r.yMax);
                    for (int c = 0; c < StackColumns; c++)
                    {
                        float x = cx0 - bagW / 2f + bagW * (c + 0.5f) / StackColumns;   // 列の真ん中
                        if (x >= r.xMin && x <= r.xMax) stackColTop[c] = Mathf.Max(stackColTop[c], r.yMax);
                    }
                }
                foreach (var go in p.inBag) if (go != null) Measure(go);
                foreach (var go in p.dropped) if (go != null && go != p.held && InsideBagLook(go.transform.position)) Measure(go);
                float top;
                if (stackCameraCoverRatio > 0f)
                {
                    // 線を越えている割合で決める(stackCameraCoverRatio。初め 0.8): 袋の幅の8割の列が届いている高さを山の高さにする。
                    // (ネギを1本立てただけでは、細い所しか届いていないので上がらない)
                    System.Array.Copy(stackColTop, stackColSorted, StackColumns);
                    System.Array.Sort(stackColSorted);   // 低い順
                    int k = Mathf.Clamp(Mathf.CeilToInt(StackColumns * Mathf.Clamp01(stackCameraCoverRatio)), 1, StackColumns);
                    top = stackColSorted[StackColumns - k];   // 高い方から k 番目 = k 本以上の列が届いている高さ
                }
                // 山の高さ: stackCameraBothSides なら、左右の低いほう(片方だけ高く積んでも上げない)。OFF なら高いほう
                // (カーソルに近づいたら上げるとき stackCameraNearCursor は、ぶつからないように、いちばん高い所で決める)
                else top = stackCameraBothSides && !stackCameraNearCursor ? Mathf.Min(leftTop, rightTop) : Mathf.Max(leftTop, rightTop);
                // stackCameraFromBagTop なら、山が袋の絵の上のはしを超えるまでは上げない(袋の中に詰めているうちは動かさない)
                bool overBag = !stackCameraFromBagTop || stackCameraNearCursor || top > BagLookTop();
                float need = top > float.MinValue && overBag ? Mathf.Clamp(top - lineY, 0f, Mathf.Max(0f, stackCameraMaxShift)) : 0f;
                // 商品を入れる高さ(手のカーソル)と重ならないように(stackCameraKeepClear。初め ON):
                // いちばん高い所が、カーソルの高さから「持っている商品の半分の高さ + すき間」より上に来たら、割合に関係なく上げる
                if (stackCameraKeepClear)
                {
                    float maxTop = Mathf.Max(leftTop, rightTop);
                    float heldHalf = p.held != null && ShapeRect(p.held, out Rect hr) ? hr.height / 2f : 1f;
                    float clear = Mathf.Max(view.y * Mathf.Max(0f, stackCameraCursorGap), heldHalf + Mathf.Max(0f, stackCameraClearMargin));
                    float safeLine = dropHeight - clear;   // カメラを上げていないときの、山がここより上に来てはいけない高さ
                    if (maxTop > float.MinValue) need = Mathf.Max(need, Mathf.Clamp(maxTop - safeLine, 0f, Mathf.Max(0f, stackCameraMaxShift)));
                }
                // 上げるのは線を超えたときだけ。一度に stackCameraStep だけ余分に上げて、そのあとはしばらく動かさない(いちいち動かさない)。
                // 下げるのは stackCameraGoDown が ON のときだけ(線より stackCameraDownMargin 以上低くなってから)
                // stackCameraOnce(初め ON)なら、上げるのは1回だけ(一度上がったら、それ以上は上げない)
                // 上がる高さ: stackCameraRise(画面の高さの割合)が 0 より大きければ、いつもその高さだけ上げる。0 なら超えた分 + stackCameraStep
                // stackCameraFollow(初め ON): 積み上げが進むごとに追従する(止まった山のてっぺんが、いつも線の高さに来るように上げる)。
                // 1回だけ・決まった高さ(stackCameraOnce・stackCameraRise・stackCameraStep)は使わない
                if (stackCameraFollow)
                {
                    // 少し多めに上げる(stackCameraFollowLead。画面の高さの割合)。1つ積むたびに少しずつ動くのを減らして、上に余裕を作る
                    float lead = view.y * Mathf.Max(0f, stackCameraFollowLead);
                    if (need > p.stackTarget) p.stackTarget = Mathf.Min(need + lead, Mathf.Max(0f, stackCameraMaxShift));
                    else if (stackCameraGoDown && need < p.stackTarget - Mathf.Max(0f, stackCameraDownMargin)) p.stackTarget = need;
                }
                else if (need > p.stackTarget && !(stackCameraOnce && p.stackTarget > 0f))
                    p.stackTarget = Mathf.Min(stackCameraRise > 0f ? p.stackTarget + view.y * stackCameraRise : need + Mathf.Max(0f, stackCameraStep),
                                              Mathf.Max(0f, stackCameraMaxShift));
                else if (stackCameraGoDown && need < p.stackTarget - Mathf.Max(0f, stackCameraStep) - Mathf.Max(0f, stackCameraDownMargin)) p.stackTarget = need;
            }
            p.stackShift = Mathf.MoveTowards(p.stackShift, p.stackTarget, Mathf.Max(0.1f, stackCameraSpeed) * Time.deltaTime);

            // 確かめる用の線(画面の中では同じ高さに見える)
            if (stackCameraLineVisible && p.stackLine == null)
            {
                p.stackLine = MakeBagPart($"StackCameraLine_{p.name}", null, p.layer, stackCameraLineColor, 4000, false).GetComponent<SpriteRenderer>();
            }
            if (p.stackLine != null)
            {
                p.stackLine.gameObject.SetActive(stackCameraLineVisible);
                p.stackLine.color = stackCameraLineColor;
                SetRect(p.stackLine.transform, 0f, lineY + CameraYOf(p), view.x * 2f, Mathf.Max(0.03f, view.y * 0.006f));
            }
        }
    }
}
