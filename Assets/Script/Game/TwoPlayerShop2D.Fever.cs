using System.Collections.Generic;
using UnityEngine;

// フィーバー(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「フィーバー」)
// 前の「高額ラッシュ」の区間(タイマーのゲージの、高額商品が並び始める「?」のマークから終わりまで。HighRankZoneStart)を、
// 単純な「フィーバー」にする(2026-12-22 プログラマー)。フィーバーに入ると:
//  - 画面のふちに、パチンコのフィーバーのような虹色のもやが出る(ぼんやりした光の丸を、ふちに沿ってすき間なく並べる。
//    色はふちに沿って虹色で、時間とともに流れる。大きさ・濃さがゆらゆら変わる)。棚の画面と、1P/2P の画面(feverFrameOnPlayers)
//  - 棚に並ぶ商品の密度が高くなる: 棚を並べるとき(画面の外で棚が回ったとき)、段に入りきらなかった所に、
//    あいた幅に入る商品を山札から引いて足す(TwoPlayerShop2D.ShelfPack.cs の PackSection から FeverFillRow)。商品どうしが近くなる
//  - 棚が流れる速さが feverShelfSpeed 倍になる(TwoPlayerShop2D.Shelf.cs の UpdateShelfScroll。ふわっと速くなる)
//  - 高額商品が出やすくなるのは、前と同じ(ランクの出始め rankStartProgress・出やすさ rankWeightsEnd)
// 絵はすべてスクリプトで描く(光の丸は GetSoftGlowSprite)
public partial class TwoPlayerShop2D
{
    float feverBlend;   // 0 = いつも・1 = フィーバー(ふわっと切り替える)

    class FeverFrame { public Transform root; public List<SpriteRenderer> blobs = new List<SpriteRenderer>(); }
    readonly FeverFrame[] feverFrames = new FeverFrame[3];   // [0] 棚の画面・[1] 1P・[2] 2P

    // 今フィーバー中か
    bool FeverOn
    {
        get
        {
            if (!feverEnabled || InEntry || entryPhase == -1 || IsTimeUp || matchTime <= 0f || shooterOn) return false;
            float start = HighRankZoneStart();
            return start > 0f && timeLeft > 0f && timeLeft <= start;
        }
    }

    // 棚が流れる速さの倍率(フィーバーで feverShelfSpeed 倍。ふわっと変わる)
    float FeverShelfSpeedRate => Mathf.Lerp(1f, Mathf.Max(0.1f, feverShelfSpeed), feverBlend);

    // LateUpdate から毎フレーム
    void UpdateFever()
    {
        float to = FeverOn ? 1f : 0f;
        feverBlend = Mathf.MoveTowards(feverBlend, to, Time.deltaTime / 0.6f);
        bool show = feverFrame && feverBlend > 0.001f;
        UpdateFeverFrame(0, show, layerShop, ShopVisibleRect());
        UpdateFeverFrame(1, show && feverFrameOnPlayers && p1 != null, p1 != null ? p1.layer : 0, PlayerVisibleRect(p1));
        UpdateFeverFrame(2, show && feverFrameOnPlayers && p2 != null, p2 != null ? p2.layer : 0, PlayerVisibleRect(p2));
    }

    // 棚の画面に今映っている範囲(ゲームの位置)
    Rect ShopVisibleRect()
    {
        Vector2 view = ShopViewSize();
        Vector2 c = Vector2.zero;
        float w = view.x, h = view.y;
        if (switcher != null && screenShop >= 0 && screenShop < switcher.screens.Length)
        {
            var cam = switcher.screens[screenShop].camera;
            if (cam != null && cam.orthographic)
            {
                h = cam.orthographicSize * 2f;
                w = h * cam.aspect;
                if ((view.x < view.y) != (w < h)) { float t = w; w = h; h = t; }   // 画面を回しているときは縦横が入れ替わる
                c = new Vector2(cam.transform.position.x, cam.transform.position.y);
            }
        }
        return new Rect(c.x - w / 2f, c.y - h / 2f, w, h);
    }

    // 画面 i のふちの虹色のもや
    void UpdateFeverFrame(int i, bool on, int layer, Rect r)
    {
        var f = feverFrames[i];
        if (!on)
        {
            if (f != null && f.root != null) f.root.gameObject.SetActive(false);
            return;
        }
        if (f == null || f.root == null)
        {
            f = feverFrames[i] = new FeverFrame { root = new GameObject($"FeverFrame{i}").transform };
        }
        f.root.gameObject.SetActive(true);
        if (f.root.gameObject.layer != layer) SetLayer(f.root.gameObject, layer);

        // もやの太さ(画面の短いほうの長さの割合)。丸はふちの線の上に置くので、内側に半分だけ見える
        float thick = Mathf.Min(r.width, r.height) * Mathf.Clamp(feverFrameWidth, 0.01f, 0.3f);
        float blob = thick * 2.2f;
        float per = 2f * (r.width + r.height);
        int n = Mathf.Clamp(Mathf.CeilToInt(per / Mathf.Max(0.01f, thick * 0.9f)), 8, 160);   // すき間ができない数
        Sprite glow = GetSoftGlowSprite();
        while (f.blobs.Count < n)
        {
            var sr = new GameObject("Haze").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(f.root, false);
            sr.gameObject.layer = layer;
            sr.sprite = glow;
            f.blobs.Add(sr);
        }
        float time = Time.time;
        float hueSpeed = feverFrameHueSpeed;
        float alpha = Mathf.Clamp01(feverFrameAlpha) * feverBlend;
        float gs = glow.bounds.size.x;
        for (int k = 0; k < f.blobs.Count; k++)
        {
            var sr = f.blobs[k];
            if (k >= n) { sr.enabled = false; continue; }
            sr.enabled = true;
            sr.sortingOrder = 2890;   // 商品・袋より手前。手(2900)より奥
            float u = (k + 0.5f) / n;                       // ふちに沿った位置(0〜1。左下から反時計回り)
            Vector2 pos = PerimeterPoint(r, u * per);
            // ゆらゆら: 丸ごとに少しずつずらして、大きさと濃さを変える
            float wob = 0.5f + 0.5f * Mathf.Sin(time * 3.1f + k * 1.7f);
            float wob2 = 0.5f + 0.5f * Mathf.Sin(time * 4.7f + k * 0.9f);
            float s = blob * Mathf.Lerp(0.8f, 1.25f, wob);
            sr.transform.position = new Vector3(pos.x, pos.y, -0.6f);
            sr.transform.localScale = Vector3.one * (s / Mathf.Max(0.01f, gs));
            Color c = Color.HSVToRGB(Mathf.Repeat(u * 2f - time * hueSpeed, 1f), 0.75f, 1f);   // ふちに沿って虹色(1周で2回)。時間とともに流れる
            c.a = alpha * Mathf.Lerp(0.55f, 1f, wob2);
            sr.color = c;
        }
    }

    // 四角 r のふちを、左下から反時計回りに d だけ進んだ所
    static Vector2 PerimeterPoint(Rect r, float d)
    {
        float w = r.width, h = r.height;
        d = Mathf.Repeat(d, 2f * (w + h));
        if (d < w) return new Vector2(r.xMin + d, r.yMin);                 // 下
        d -= w;
        if (d < h) return new Vector2(r.xMax, r.yMin + d);                 // 右
        d -= h;
        if (d < w) return new Vector2(r.xMax - d, r.yMax);                 // 上
        d -= w;
        return new Vector2(r.xMin, r.yMax - d);                            // 左
    }

    // フィーバー中に棚を並べるとき: 段に入りきらずにあいた所(dropped)に、残りの幅に入る商品を山札から引いて足す。
    // 足した商品は items などの一覧の後ろに加える(このあと左から並べる)。入る商品が見つからなければ、その所は空けたまま
    void FeverFillRow(List<ShelfSlot> dropped, List<ShelfSlot> items, List<float> angles, List<float> widths, List<float> centers, List<float> overs,
                      float W, float forbW, float minGap, float nominalW, float roomH)
    {
        if (!FeverOn || !UseDeck || dropped.Count == 0) return;
        float gapF = Mathf.Max(minGap, feverShelfGap);
        foreach (var s in dropped)
        {
            float used = forbW + gapF * (items.Count + 2);
            foreach (var w in widths) used += w;
            float room = W - used;
            if (room <= 0.2f) break;
            int idx = slots.IndexOf(s);
            if (idx < 0) continue;
            bool placed = false;
            for (int t = 0; t < 6 && !placed; t++)
            {
                s.product = DrawCard();
                if (s.product < 0) break;
                s.blockedBy = null;
                s.packedOut = false;
                PlaceProduct(s);
                if (s.go == null) { s.product = -1; continue; }
                s.pos = ShelfSlotPosition(idx);
                MeasurePackPose(s.go, s, nominalW * 0.96f, roomH, out float ang, out float w, out float cx, out float over);
                if (w <= room)
                {
                    items.Add(s); angles.Add(ang); widths.Add(w); centers.Add(cx); overs.Add(over);
                    placed = true;
                }
                else DropPacked(s);   // 入らない: 山札へ戻して、もう一度引く
            }
            if (!placed && s.go == null) { s.packedOut = true; SetSlotTag(s); }
        }
    }
}
