using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// キックのチュートリアル「段ボールイベント」(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「キックのチュートリアル(段ボールイベント)」)
// 試合が始まって boxEventTime 秒(20秒)たったら、棚の画面を段ボールでふさいで、商品を取れなくする。
//  - 棚の左半分は 1P の段ボール、右半分は 2P の段ボール。それぞれのプレイヤーがキック(X → X)すると、自分の側の段ボールが吹き飛ぶ
//  - 2人ともキックしたら「棚が開いた！」→ 棚がまた使えるようになる。それまでは2人とも商品を取れない(TryPickUp)
//  - 始まるときに、2人ともキックのゲージを満タンにする(boxEventGiveCharge。キックを知らなくても蹴れるように)
//  - この間のキックは、自分の側の段ボールを壊し、相手の袋もいつもより強く(boxEventShakeBoost 倍)揺らす(キックで袋が揺れることを伝えるため。LockKick から BoxEventKick)
//  - この間は制限時間を止める(boxEventPauseTimer。TwoPlayerShop2D.Timer.cs)
//  - 段ボールの絵はスクリプトで描く(GetBoxSprite)。シーンは使わない
public partial class TwoPlayerShop2D
{
    bool boxEventActive, boxEventDone;
    readonly bool[] boxEventKicked = new bool[2];
    readonly List<SpriteRenderer>[] boxEventBoxes = { new List<SpriteRenderer>(), new List<SpriteRenderer>() };
    GameObject boxEventRoot;
    TextMesh boxEventBanner, boxEventStatus;
    readonly TextMesh[] boxEventPlayerText = new TextMesh[2];
    static Sprite boxSprite;

    bool BoxEventPausingTimer => boxEventActive && boxEventPauseTimer;

    // LateUpdate から毎フレーム
    void UpdateBoxEvent()
    {
        if (!boxEventEnabled || p1 == null || p2 == null) return;
        if (!boxEventActive)
        {
            if (boxEventDone || InEntry || entryPhase == -1 || shooterOn || IsTimeUp || timeLeft < 0f || gameTime <= 0f) return;
            if (gameTime - timeLeft >= Mathf.Max(0f, boxEventTime)) StartBoxEvent();
            return;
        }
        if (IsTimeUp) { EndBoxEvent(); return; }

        // 文字(1P/2P の画面はカメラが上がっても同じ所)
        Vector2 pv = PlayerViewSize();
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var tm = boxEventPlayerText[i];
            if (tm == null) continue;
            tm.text = boxEventKicked[i] ? "OK！\n相手を待っている…" : (p.held != null ? "商品を落としてから\nXでキック！" : "Xでキック！\n段ボールを壊せ");
            tm.color = boxEventKicked[i] ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.85f, 0.2f);
            SetTextSize(tm, FitSize(tm.text, pv.x * 0.8f, pv.y * 0.18f, 0.12f));
            tm.transform.position = new Vector3(0f, pv.y * 0.18f + CameraYOf(p), -1f);
            float pulse = boxEventKicked[i] ? 1f : 1f + 0.05f * Mathf.Sin(Time.time * 6f);
            tm.transform.localScale = Vector3.one * pulse;
        }
        if (boxEventStatus != null)
            boxEventStatus.text = $"{p1.name} {(boxEventKicked[0] ? "OK！" : "まだ")}　　{p2.name} {(boxEventKicked[1] ? "OK！" : "まだ")}";
    }

    void StartBoxEvent()
    {
        boxEventActive = true;
        boxEventKicked[0] = boxEventKicked[1] = false;
        lastEvent = "段ボールで棚がふさがれた！ 2人ともキックで壊そう";
        Debug.Log($"[Shop2D] {lastEvent}");
        boxEventRoot = new GameObject("BoxEvent");
        boxEventRoot.layer = layerShop;

        // 段ボール: 棚の範囲を、左半分(1P)・右半分(2P)に分けて、それぞれ 2列 x 段の数 だけ積む(少し傾けて、少し重ねる)
        Rect a = ShelfArea();
        int rows = Mathf.Max(1, ShelfRows);
        float cw = a.width / 4f, ch = a.height / rows;
        var rnd = new System.Random(7);
        for (int side = 0; side < 2; side++)
        {
            boxEventBoxes[side].Clear();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < 2; c++)
                {
                    var sr = new GameObject("Box").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(boxEventRoot.transform, false);
                    sr.gameObject.layer = layerShop;
                    sr.sprite = GetBoxSprite();
                    sr.sortingOrder = 2600 + r * 4 + c;
                    float x = a.xMin + cw * (side * 2 + c + 0.5f);
                    float y = a.yMax - ch * (r + 0.5f);
                    Vector2 ss = sr.sprite.bounds.size;
                    float k = 1.12f;   // 少し大きくして、すき間なくふさぐ
                    sr.transform.localScale = new Vector3(cw * k / ss.x, ch * k / ss.y, 1f);
                    sr.transform.position = new Vector3(x + (float)(rnd.NextDouble() - 0.5) * cw * 0.08f, y + (float)(rnd.NextDouble() - 0.5) * ch * 0.06f, -0.5f);
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, (float)(rnd.NextDouble() - 0.5) * 8f);
                    boxEventBoxes[side].Add(sr);
                }
        }

        // 棚の画面の文字
        Vector2 sv = ShopViewSize();
        boxEventBanner = MakeText("BoxBanner", boxEventRoot.transform, layerShop, "段ボールで棚がふさがれた！\n2人ともキック(X)で壊せ！", new Color(1f, 0.9f, 0.3f), 2690);
        boxEventBanner.fontStyle = FontStyle.Bold;
        SetTextSize(boxEventBanner, FitSize(boxEventBanner.text, sv.x * 0.9f, sv.y * 0.14f, 0.12f));
        boxEventBanner.transform.position = new Vector3(0f, a.yMax - a.height * 0.12f, -1f);
        boxEventStatus = MakeText("BoxStatus", boxEventRoot.transform, layerShop, "", Color.white, 2690);
        boxEventStatus.fontStyle = FontStyle.Bold;
        SetTextSize(boxEventStatus, FitSize("1P OK！　　2P OK！", sv.x * 0.8f, sv.y * 0.06f, 0.08f));
        boxEventStatus.transform.position = new Vector3(0f, a.yMin + a.height * 0.08f, -1f);

        // 1P/2P の画面の文字
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            boxEventPlayerText[i] = MakeText($"BoxPlayerText{i + 1}", boxEventRoot.transform, p.layer, "", Color.white, 2690);
            boxEventPlayerText[i].fontStyle = FontStyle.Bold;
        }

        // キックを知らなくても蹴れるように、2人ともゲージを満タンにする
        if (boxEventGiveCharge)
            foreach (var p in new[] { p1, p2 }) { p.kickChargeCount = Mathf.Max(p.kickChargeCount, Mathf.Max(1, kickChargeItems)); p.kickCooldown = 0f; }
    }

    // イベント中のキック(LockKick から)。イベント中なら true(相手の袋は強めに揺らす)
    bool BoxEventKick(Player p)
    {
        if (!boxEventActive) return false;
        int i = p == p1 ? 0 : 1;
        if (!boxEventKicked[i])
        {
            boxEventKicked[i] = true;
            StartCoroutine(BreakBoxes(i));
            lastEvent = $"{p.name}がキックで段ボールを壊した！";
            Debug.Log($"[Shop2D] {lastEvent}");
            if (boxEventKicked[0] && boxEventKicked[1]) StartCoroutine(FinishBoxEvent());
        }
        return true;
    }

    // その側の段ボールを吹き飛ばす(回りながら外へ飛んで、小さくなって消える)
    IEnumerator BreakBoxes(int side)
    {
        var boxes = new List<SpriteRenderer>(boxEventBoxes[side]);
        if (boxes.Count > 0)
        {
            Vector3 c = Vector3.zero;
            foreach (var b in boxes) c += b.transform.position;
            c /= boxes.Count;
            StartCoroutine(Popup(layerShop, (Vector2)c, "バキッ！！", new Color(1f, 0.5f, 0.2f), 0.16f));
        }
        var vel = new List<Vector3>();
        var spin = new List<float>();
        var start = new List<Vector3>();
        foreach (var b in boxes)
        {
            float dir = side == 0 ? -1f : 1f;
            vel.Add(new Vector3(dir * Random.Range(4f, 9f), Random.Range(4f, 10f), 0f));
            spin.Add(Random.Range(-540f, 540f));
            start.Add(b.transform.localScale);
        }
        const float time = 0.8f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            for (int k = 0; k < boxes.Count; k++)
            {
                var b = boxes[k];
                if (b == null) continue;
                vel[k] += Vector3.down * 18f * Time.deltaTime;
                b.transform.position += vel[k] * Time.deltaTime;
                b.transform.Rotate(0f, 0f, spin[k] * Time.deltaTime);
                b.transform.localScale = start[k] * Mathf.Lerp(1f, 0.6f, t / time);
                b.color = new Color(1f, 1f, 1f, 1f - t / time);
            }
            yield return null;
        }
        foreach (var b in boxes) if (b != null) Destroy(b.gameObject);
        boxEventBoxes[side].Clear();
    }

    IEnumerator FinishBoxEvent()
    {
        if (boxEventBanner != null)
        {
            boxEventBanner.text = "棚が開いた！";
            boxEventBanner.color = new Color(0.5f, 1f, 0.5f);
        }
        yield return new WaitForSeconds(1.2f);
        EndBoxEvent();
    }

    void EndBoxEvent()
    {
        boxEventActive = false;
        boxEventDone = true;
        if (boxEventRoot != null) Destroy(boxEventRoot);
        boxEventRoot = null;
        lastEvent = "棚が開いた！ 商品を取れるようになった";
    }

    // 段ボールの絵: 茶色の箱・ふちは濃く・真ん中に横のガムテープ・上のふたの合わせ目
    static Sprite GetBoxSprite()
    {
        if (boxSprite != null) return boxSprite;
        const int w = 96, h = 72;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        Color body = new Color(0.78f, 0.58f, 0.36f), edge = new Color(0.5f, 0.35f, 0.2f), tape = new Color(0.86f, 0.75f, 0.55f), seam = new Color(0.62f, 0.45f, 0.27f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = body;
                if (Mathf.Abs(y - h * 0.62f) < h * 0.08f) c = tape;                        // ガムテープ
                else if (Mathf.Abs(x - w / 2f) < 1.2f && y > h * 0.62f) c = seam;           // ふたの合わせ目
                if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3) c = edge;                    // ふち
                c *= 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);              // 紙のむら
                c.a = 1f;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        boxSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
        return boxSprite;
    }
}
