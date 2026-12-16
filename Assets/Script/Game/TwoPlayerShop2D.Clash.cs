using UnityEngine;

public enum ClashMode
{
    Mash,     // Aボタンを連打して、先に決まった回数押した方が勝ち
    Timing,   // ゲージが 0→最大→0 と往復し、最大に近いところで止めた方が勝ち(前の方式)
}

// 掴み合い(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
public partial class TwoPlayerShop2D
{
    // 掴み合い(2人が同じ商品を掴んだとき)
    class Clash
    {
        public GameObject product;
        public float time;                          // 始まってからの秒数
        public readonly float[] value = new float[2];
        public readonly bool[] locked = new bool[2];
        public readonly float[] offset = new float[2];   // ゲージの動き出しを少しずらす
        public readonly int[] presses = new int[2];       // 連打: 押した回数
        public Player winner;                       // null のまま結果表示が終わったら引き分け → やり直し
        public float resultTimer;                   // 0より大きい間は勝ち負けを表示中
        public GameObject root;
        public readonly Transform[] fill = new Transform[2];   // ゲージの中身(形で切り抜く)
        public readonly SpriteRenderer[] fillSr = new SpriteRenderer[2];
        public TextMesh title, result;
        public GameObject gauge;                    // ゲージ一式(始まりの表示の間は隠す)
        public GameObject intro;                    // 始まりの表示「掴み合い発生‼」(帯と文字)
        public Transform introBand;
        public TextMesh introText;
        public float introTimer;                    // 0より大きい間は始まりの表示中(連打はまだ数えない)
        public GameObject hint;                     // 始まりの表示のあとの遊び方の帯「Aボタンを相手より早く10回連打‼」
        public float hintTimer, hintTotal;          // 0より大きい間は遊び方の帯を出している(連打はまだ数えない)
    }

    Clash clash;
    bool ClashPausingTimer => clash != null && clashPauseTimer;   // 掴み合いの間は制限時間を止める(TwoPlayerShop2D.Timer.cs)

    // 掴み合いの間は、2人の手(カーソル)を出さない(LateUpdate から毎フレーム。手を動かす所が毎フレーム出し直すので、そのあとで消す)
    // 掴み合いの間(clashHideHands)・キックのチュートリアル(段ボールイベント)の間(boxEventHideHands)は、2人の手を出さない
    void HideHandsDuringClash()
    {
        bool hide = (clash != null && clashHideHands) || (boxEventActive && boxEventHideHands);
        if (!hide) return;
        foreach (var p in new[] { p1, p2 })
        {
            if (p == null) continue;
            if (p.cursorShop != null) p.cursorShop.gameObject.SetActive(false);
            if (p.cursorOwn != null) p.cursorOwn.gameObject.SetActive(false);
        }
    }
    // 掴み合いの間は、2人の袋の画面を暗くする(Clash Dark Players。暗さ Clash Dark Amount)。終わったら元に戻す。
    // 「勝ち」「負け」の文字(2500)より奥に置くので、決着の文字は暗くならない。LateUpdate から毎フレーム
    readonly Transform[] clashDark = new Transform[2];
    float clashDarkNow;   // 今の暗さ(0〜1。ふわっと変える)
    void UpdateClashDark()
    {
        bool on = clash != null && clashDarkPlayers;
        clashDarkNow = Mathf.MoveTowards(clashDarkNow, on ? 1f : 0f, Time.deltaTime / 0.25f);
        Vector2 pv = PlayerViewSize();
        for (int i = 0; i < 2; i++)
        {
            Player p = i == 0 ? p1 : p2;
            if (p == null) continue;
            if (clashDark[i] == null)
            {
                if (clashDarkNow <= 0f) continue;
                clashDark[i] = MakeBagPart($"ClashDark{i + 1}P", null, p.layer, Color.black, 2450, false);   // 商品・袋より手前・「勝ち」「負け」(2500)より奥
            }
            var t = clashDark[i];
            t.gameObject.SetActive(clashDarkNow > 0f);
            if (clashDarkNow <= 0f) continue;
            SetRect(t, 0f, CameraYOf(p), pv.x * 2f, pv.y * 2f);   // 画面より広めに
            t.position = new Vector3(t.position.x, t.position.y, -0.8f);
            t.GetComponent<SpriteRenderer>().color = new Color(0f, 0f, 0f, Mathf.Clamp01(clashDarkAmount) * clashDarkNow);
        }
    }

    const float ClashBarWidth = 6.4f, ClashBarHeight = 1.1f, ClashBarEdge = 7.6f;

    // ---------- 掴み合い ----------

    float clashInputLockUntil;   // この時刻までは A を「掴む・離す」にしない(掴み合いが終わった直後)

    void StartClash(GameObject go)
    {
        go.GetComponent<SpriteRenderer>().color = originalColors[go];

        clash = new Clash { product = go };
        clash.offset[0] = Random.value;
        clash.offset[1] = Random.value;

        clash.root = new GameObject("Clash");
        clash.root.layer = layerShop;
        clash.gauge = new GameObject("Gauge");
        clash.gauge.layer = layerShop;
        clash.gauge.transform.SetParent(clash.root.transform, false);

        if (clashGaugeDiagonal) BuildDiagonalClash(clash.gauge.transform);
        else BuildHorizontalClash(clash.gauge.transform);

        // 始まりの表示: 棚の画面の真ん中に、大きな帯と「掴み合い発生‼」。少し間を置いてから連打(ゲージ)を始める(Clash Intro)
        if (clashIntro && clashIntroTime > 0f)
        {
            BuildClashIntro(clash);
            clash.introTimer = clashIntroTime;
            clash.gauge.SetActive(false);
        }
        else if (clashHint && clashHintTime > 0f)   // 始まりの帯を出さないときは、遊び方の帯から
        {
            BuildClashHint(clash);
            clash.hintTimer = clash.hintTotal = clashHintTime;
            clash.gauge.SetActive(false);
        }

        lastEvent = $"掴み合い！ {go.name}";
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    // 横に2本(前の形): 1Pは左、2Pは右。どちらも真ん中(VS)に向かって太くなりながら伸びる
    void BuildHorizontalClash(Transform t)
    {
        float y = clashGaugeY;

        // 背景
        MakeClashRect(t, "Panel", 0f, y + 0.7f, 17.8f, 3.6f, new Color(0f, 0f, 0f, 0.6f), 2000);
        for (int i = 0; i < 2; i++)
        {
            BuildClashBar(t, i, new Vector3(i == 0 ? -ClashBarEdge : ClashBarEdge, y, 0f), 0f, new Vector3(i == 0 ? 1f : -1f, 1f, 1f));
            float outer = i == 0 ? -ClashBarEdge : ClashBarEdge;
            MakeText($"Name{i + 1}", t, layerShop, i == 0 ? "1P" : "2P", Color.white, 2006).transform.position = new Vector3(outer * 0.75f, y - 0.95f, 0f);
        }
        var vs = MakeText("VS", t, layerShop, "VS", new Color(1f, 0.95f, 0.3f), 2006);
        vs.transform.position = new Vector3(0f, y + 0.1f, 0f);
        SetTextSize(vs, 0.14f);
        clash.title = MakeText("Title", t, layerShop, ClashTitle(), Color.white, 2006);
        clash.title.transform.position = new Vector3(0f, y + 1.9f, 0f);
        clash.result = MakeText("Result", t, layerShop, "", new Color(1f, 0.95f, 0.3f), 2007);
        clash.result.transform.position = new Vector3(0f, y + 1.1f, 0f);
        SetTextSize(clash.result, 0.12f);

        FitToShopView(t, clashGaugeY);   // 真ん中に出す / 縦の画面でもはみ出さないように縮める
    }

    // 斜めに2本(画面を大きく使う形): 1P は左下から、2P は右上から、真ん中の VS に向かって太くなりながら伸びる
    void BuildDiagonalClash(Transform t)
    {
        Vector2 view = ShopViewSize();
        float size = Mathf.Min(view.x, view.y) / 8f;   // 文字の大きさの基準(縦の棚の幅 8 で 1)

        // 画面全体を少し暗くする
        MakeClashRect(t, "Panel", 0f, 0f, view.x + 2f, view.y + 2f, new Color(0f, 0f, 0f, 0.55f), 2000);

        // 1P の外側の端(左下)。2P は真ん中をはさんで反対(右上)
        Vector2 start = new Vector2(-view.x * 0.32f, -view.y * 0.36f);
        float gap = Mathf.Min(view.x, view.y) * 0.12f;                  // 真ん中(VS)とのすき間
        float length = Mathf.Max(1f, start.magnitude - gap);
        float thickness = Mathf.Min(view.x, view.y) * 0.28f;            // 真ん中側の太さ
        float angle = Mathf.Atan2(-start.y, -start.x) * Mathf.Rad2Deg;  // 真ん中へ向かう向き
        var scale = new Vector3(length / ClashBarWidth, thickness / ClashBarHeight, 1f);

        for (int i = 0; i < 2; i++)
        {
            Vector2 s = i == 0 ? start : -start;
            BuildClashBar(t, i, s, i == 0 ? angle : angle + 180f, scale);

            // 名前はゲージの外側の端の横(ゲージの無い側)
            var nameText = MakeText($"Name{i + 1}", t, layerShop, i == 0 ? "1P" : "2P", i == 0 ? p1.color : p2.color, 2006);
            SetTextSize(nameText, 0.12f * size);
            nameText.transform.position = s + (i == 0 ? Vector2.right : Vector2.left) * (thickness * 0.9f);
        }

        var vs = MakeText("VS", t, layerShop, "VS", new Color(1f, 0.95f, 0.3f), 2006);
        vs.transform.position = Vector3.zero;
        SetTextSize(vs, 0.2f * size);

        // 回数は画面の下の端、勝ち負けは画面の上の端(ゲージの細い先とぶつからない高さ)
        clash.title = MakeText("Title", t, layerShop, ClashTitle(), Color.white, 2006);
        SetTextSize(clash.title, 0.06f * size);
        clash.title.transform.position = new Vector3(0f, -view.y * 0.46f, 0f);
        clash.result = MakeText("Result", t, layerShop, "", new Color(1f, 0.95f, 0.3f), 2007);
        SetTextSize(clash.result, 0.12f * size);
        clash.result.transform.position = new Vector3(0f, view.y * 0.46f, 0f);
    }

    // ゲージ1本を作る。bar の中では、外側の端が x=0、真ん中側の端が x=ClashBarWidth
    void BuildClashBar(Transform t, int i, Vector3 position, float angle, Vector3 scale)
    {
        var bar = new GameObject($"Gauge{i + 1}").transform;
        bar.SetParent(t);
        bar.gameObject.layer = layerShop;
        bar.position = position;
        bar.rotation = Quaternion.Euler(0f, 0f, angle);
        bar.localScale = scale;

        // ふち(白) → 中の暗い部分 → 金色(パーフェクトの範囲) → 中身(プレイヤーの色)
        MakeGaugeShape(bar, "Frame", -0.12f, ClashBarWidth + 0.24f, ClashBarHeight + 0.24f, new Color(0.9f, 1f, 1f), 2001);
        MakeGaugeShape(bar, "Back", 0f, ClashBarWidth, ClashBarHeight, new Color(0.12f, 0.12f, 0.15f), 2002);
        var mask = new GameObject("Mask");
        mask.layer = layerShop;
        mask.transform.SetParent(bar, false);
        mask.transform.localScale = new Vector3(ClashBarWidth, ClashBarHeight / GetGaugeSprite().bounds.size.y, 1f);
        mask.AddComponent<SpriteMask>().sprite = GetGaugeSprite();

        if (clashMode == ClashMode.Timing)
        {
            float perfectW = ClashBarWidth * (1f - clashPerfect);
            MakeGaugeFill(bar, "Perfect", ClashBarWidth - perfectW, perfectW, new Color(1f, 0.85f, 0.2f, 0.6f), 2003);
        }
        var fillSr = MakeGaugeFill(bar, "Fill", 0f, 0f, i == 0 ? p1.color : p2.color, 2004);
        clash.fill[i] = fillSr.transform;
        clash.fillSr[i] = fillSr;
    }

    // ゲージの形(細い外側から、真ん中に向かって太くなる)。bar の中で x=from から幅 w
    void MakeGaugeShape(Transform bar, string objName, float from, float w, float h, Color color, int order)
    {
        var go = new GameObject(objName);
        go.layer = bar.gameObject.layer;   // ゲージを出す画面のレイヤー
        go.transform.SetParent(bar, false);
        go.transform.localPosition = new Vector3(from, 0f, 0f);
        go.transform.localScale = new Vector3(w, h / GetGaugeSprite().bounds.size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetGaugeSprite();
        sr.color = color;
        sr.sortingOrder = order;
    }

    // ゲージの中身。四角をゲージの形で切り抜いて表示する
    SpriteRenderer MakeGaugeFill(Transform bar, string objName, float from, float w, Color color, int order)
    {
        var go = new GameObject(objName);
        go.layer = bar.gameObject.layer;
        go.transform.SetParent(bar, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = color;
        sr.sortingOrder = order;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        SetGaugeFill(go.transform, from, w);
        return sr;
    }

    void SetGaugeFill(Transform fill, float from, float w)
    {
        fill.localPosition = new Vector3(from + w / 2f, 0f, 0f);
        fill.localScale = new Vector3(w, ClashBarHeight + 0.2f, 1f);
    }

    Transform MakeClashRect(Transform parent, string objName, float cx, float cy, float w, float h, Color color, int order)
    {
        var tr = MakeBagPart(objName, parent, layerShop, color, order, false);
        SetRect(tr, cx, cy, w, h);
        return tr;
    }

    void UpdateClash(bool press1, bool press2)
    {
        var c = clash;

        // 始まりの表示中(この間の A は連打に数えない)
        if (c.introTimer > 0f)
        {
            c.introTimer -= Time.deltaTime;
            AnimateClashIntro(c);
            if (c.introTimer > 0f) return;
            if (c.intro != null) Destroy(c.intro);
            // 続けて遊び方の帯(Clash Hint)。出さないならすぐゲージ
            if (clashHint && clashHintTime > 0f) { BuildClashHint(c); c.hintTimer = c.hintTotal = clashHintTime; }
            else c.gauge.SetActive(true);
            return;
        }

        // 遊び方の帯の表示中(この間の A も連打に数えない)
        if (c.hintTimer > 0f)
        {
            c.hintTimer -= Time.deltaTime;
            AnimateClashHint(c);
            if (c.hintTimer > 0f) return;
            if (c.hint != null) Destroy(c.hint);
            c.gauge.SetActive(true);
            return;
        }

        // 勝ち負けの表示中
        if (c.resultTimer > 0f)
        {
            c.resultTimer -= Time.deltaTime;
            if (c.resultTimer > 0f) return;
            if (c.winner != null) EndClash();
            else RestartClash();
            return;
        }

        if (clashMode == ClashMode.Mash)
        {
            UpdateMash(press1, press2);
            return;
        }

        c.time += Time.deltaTime;
        bool[] pressed = { press1, press2 };
        for (int i = 0; i < 2; i++)
        {
            if (c.locked[i]) continue;
            // 0 → 1(最大) → 0 と往復する
            c.value[i] = Mathf.PingPong((c.time + c.offset[i]) * clashGaugeSpeed * 2f, 1f);
            if (pressed[i])
            {
                c.locked[i] = true;
                c.fillSr[i].color = Color.white;   // 止めたら白く光る
            }
        }

        for (int i = 0; i < 2; i++)
            SetGaugeFill(c.fill[i], 0f, ClashBarWidth * c.value[i]);

        // 2人とも押すまで終わらない
        if (!c.locked[0] || !c.locked[1]) return;

        // 2人とも止めた → 最大に近い方の勝ち。表示の数字(0〜100)が同じなら引き分けでやり直し
        int score1 = Mathf.RoundToInt(c.value[0] * 100), score2 = Mathf.RoundToInt(c.value[1] * 100);
        c.title.text = $"1P {score1}  -  {score2} 2P";
        c.resultTimer = clashResultTime;
        if (score1 == score2 && clashRematchOnTie)
        {
            c.result.text = "引き分け！ もう一回！";
            c.result.color = Color.white;
            lastEvent = $"掴み合い: 引き分け({score1}) → やり直し";
            Debug.Log($"[Shop2D] {lastEvent}");
            return;
        }

        int win = score1 > score2 ? 0 : score2 > score1 ? 1 : Random.Range(0, 2);   // 同点(やり直しOFF)はランダム
        c.winner = win == 0 ? p1 : p2;
        ShowClashWinLose(c.winner);
        bool perfect = c.value[win] >= clashPerfect;
        c.result.text = $"{c.winner.name}の勝ち！" + (perfect ? " パーフェクト！！" : "");
        c.result.color = c.winner.color;

        lastEvent = $"掴み合い: {c.result.text}(1P {c.value[0]:0.00} / 2P {c.value[1]:0.00})";
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    string ClashTitle()
    {
        return clashMode == ClashMode.Mash
            ? $"掴み合い！ Aを連打！ 先に{Mathf.Max(1, clashMashCount)}回！"
            : "掴み合い！ 最大に近いところでA！";
    }

    // 連打: Aを押すたびにゲージが伸び、先に clashMashCount 回押した方の勝ち
    void UpdateMash(bool press1, bool press2)
    {
        var c = clash;
        int goal = Mathf.Max(1, clashMashCount);
        bool[] pressed = { press1, press2 };
        for (int i = 0; i < 2; i++)
        {
            if (pressed[i]) c.presses[i] = Mathf.Min(goal, c.presses[i] + 1);
            SetGaugeFill(c.fill[i], 0f, ClashBarWidth * c.presses[i] / goal);
        }
        c.title.text = $"1P {c.presses[0]}  -  {c.presses[1]} 2P   (先に{goal}回)";

        bool done1 = c.presses[0] >= goal, done2 = c.presses[1] >= goal;
        if (!done1 && !done2) return;

        c.resultTimer = clashResultTime;
        for (int i = 0; i < 2; i++)
            if (c.presses[i] >= goal) c.fillSr[i].color = Color.white;   // 押し切ったら白く光る

        // 同じフレームで2人とも押し切ったら引き分け
        if (done1 && done2 && clashRematchOnTie)
        {
            c.result.text = "引き分け！ もう一回！";
            c.result.color = Color.white;
            lastEvent = "掴み合い(連打): 引き分け → やり直し";
            Debug.Log($"[Shop2D] {lastEvent}");
            return;
        }

        int win = done1 && done2 ? Random.Range(0, 2) : done1 ? 0 : 1;   // 同時(やり直しOFF)はランダム
        c.winner = win == 0 ? p1 : p2;
        ShowClashWinLose(c.winner);
        c.result.text = $"{c.winner.name}の勝ち！";
        c.result.color = c.winner.color;

        lastEvent = $"掴み合い(連打): {c.result.text}(1P {c.presses[0]} / 2P {c.presses[1]})";
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    // 引き分けのあと: ゲージを0に戻して、もう一度
    void RestartClash()
    {
        var c = clash;
        c.time = 0f;
        for (int i = 0; i < 2; i++)
        {
            c.locked[i] = false;
            c.value[i] = 0f;
            c.presses[i] = 0;
            c.offset[i] = Random.value;
            c.fillSr[i].color = i == 0 ? p1.color : p2.color;
            SetGaugeFill(c.fill[i], 0f, 0f);
        }
        c.title.text = ClashTitle();
        c.result.text = "";
    }

    // 掴み合いが決着したら、勝った人の画面に「勝ち」、負けた人の画面に「負け」を大きく出す(clashWinLoseTime 秒)
    void ShowClashWinLose(Player winner)
    {
        if (!showClashWinLose) return;
        foreach (var p in new[] { p1, p2 })
        {
            bool win = p == winner;
            StartCoroutine(BigWord(p.layer, win ? "勝ち" : "負け",
                win ? new Color(1f, 0.85f, 0.2f) : new Color(0.55f, 0.65f, 0.95f), clashWinLoseTime));
        }
    }

    // 画面の真ん中に大きな文字を出す。最初に少し大きく出て縮み、最後の2割で消える
    System.Collections.IEnumerator BigWord(int layer, string word, Color color, float duration)
    {
        Vector2 view = PlayerViewSize();
        var label = MakeText("BigWord", null, layer, word, color, 2500);   // 商品・カーソルより手前
        float size = 0.3f * Mathf.Min(view.x, view.y) / 8f;
        duration = Mathf.Max(0.1f, duration);
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            if (label == null) yield break;
            float t = time / duration;
            label.transform.position = Vector3.zero;
            SetTextSize(label, size * (t < 0.1f ? Mathf.Lerp(1.4f, 1f, t / 0.1f) : 1f));
            label.color = new Color(color.r, color.g, color.b, t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.2f);
            yield return null;
        }
        if (label != null) Destroy(label.gameObject);
    }

    // 始まりの表示を作る: 画面を横切る大きな帯(上下に黄色の線)と、まんなかに大きな文字
    void BuildClashIntro(Clash c)
    {
        Vector2 view = ShopViewSize();
        c.intro = new GameObject("ClashIntro");
        c.intro.layer = layerShop;
        c.intro.transform.SetParent(c.root.transform, false);
        var t = c.intro.transform;
        float bandH = view.y * Mathf.Clamp(clashIntroBandHeight, 0.05f, 0.6f);
        MakeClashRect(t, "Dim", 0f, 0f, view.x + 2f, view.y + 2f, new Color(0f, 0f, 0f, 0.45f), 3100);
        c.introBand = new GameObject("Band").transform;
        c.introBand.SetParent(t, false);
        MakeClashRect(c.introBand, "Fill", 0f, 0f, view.x + 2f, bandH, clashIntroBandColor, 3101);
        var line = new Color(1f, 0.85f, 0.15f, 1f);
        MakeClashRect(c.introBand, "LineTop", 0f, bandH / 2f, view.x + 2f, bandH * 0.06f, line, 3102);
        MakeClashRect(c.introBand, "LineBottom", 0f, -bandH / 2f, view.x + 2f, bandH * 0.06f, line, 3102);
        c.introText = MakeText("IntroText", t, layerShop, clashIntroText, new Color(1f, 0.95f, 0.3f), 3104);
        c.introText.fontStyle = FontStyle.Bold;
        SetTextSize(c.introText, FitSize(clashIntroText, view.x * 0.9f, bandH * 0.7f, 1f));
        c.introText.transform.position = new Vector3(0f, 0f, -1f);
        AddTextShadow(c.introText);
        AnimateClashIntro(c);
    }

    // 帯は上下に開くように出て、文字はぽんと大きく出てから少し揺れる。最後の 0.2 秒で消える
    void AnimateClashIntro(Clash c)
    {
        if (c.intro == null) return;
        float total = Mathf.Max(0.05f, clashIntroTime);
        float t = total - c.introTimer;
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f));
        float close = Mathf.Clamp01(c.introTimer / 0.2f);
        if (c.introBand != null) c.introBand.localScale = new Vector3(1f, open * close, 1f);
        if (c.introText != null)
        {
            float pop = t < 0.12f ? Mathf.Lerp(2.2f, 0.9f, t / 0.12f) : t < 0.25f ? Mathf.Lerp(0.9f, 1f, (t - 0.12f) / 0.13f) : 1f + 0.03f * Mathf.Sin(t * 25f);
            c.introText.transform.localScale = Vector3.one * pop * close;
        }
    }

    // 遊び方の帯: 「掴み合い発生‼」と同じ形・同じ色の帯(Clash Intro Band Color)に「Aボタンを相手より早く10回連打‼」(Clash Hint Format)
    void BuildClashHint(Clash c)
    {
        Vector2 view = ShopViewSize();
        c.hint = new GameObject("ClashHint");
        c.hint.layer = layerShop;
        c.hint.transform.SetParent(c.root.transform, false);
        var t = c.hint.transform;
        float bandH = view.y * Mathf.Clamp(clashIntroBandHeight, 0.05f, 0.6f);
        MakeClashRect(t, "Dim", 0f, 0f, view.x + 2f, view.y + 2f, new Color(0f, 0f, 0f, 0.45f), 3100);
        var band = new GameObject("Band").transform;
        band.SetParent(t, false);
        MakeClashRect(band, "Fill", 0f, 0f, view.x + 2f, bandH, clashIntroBandColor, 3101);
        var line = new Color(1f, 0.85f, 0.15f, 1f);
        MakeClashRect(band, "LineTop", 0f, bandH / 2f, view.x + 2f, bandH * 0.06f, line, 3102);
        MakeClashRect(band, "LineBottom", 0f, -bandH / 2f, view.x + 2f, bandH * 0.06f, line, 3102);
        string msg = ClashHintMessage();
        var text = MakeText("HintText", t, layerShop, msg, new Color(1f, 0.95f, 0.3f), 3104);
        text.fontStyle = FontStyle.Bold;
        SetTextSize(text, FitSize(msg, view.x * 0.9f, bandH * 0.75f, 1f));
        text.transform.position = new Vector3(0f, 0f, -1f);
        AddTextShadow(text);
        AnimateClashHint(c);
    }

    // 遊び方の文字({0} を連打の回数にする。書き方がおかしければそのまま出す)
    string ClashHintMessage()
    {
        string f = clashHintFormat ?? "";
        try { return string.Format(f, Mathf.Max(1, clashMashCount)); }
        catch (System.FormatException) { return f; }
    }

    // 帯は上下に開くように出て、文字はぽんと出る(「掴み合い発生‼」と同じ動き)。最後の 0.2 秒で閉じる
    void AnimateClashHint(Clash c)
    {
        if (c.hint == null) return;
        float t = c.hintTotal - c.hintTimer;
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f));
        float close = Mathf.Clamp01(c.hintTimer / 0.2f);
        var band = c.hint.transform.Find("Band");
        if (band != null) band.localScale = new Vector3(1f, open * close, 1f);
        var text = c.hint.transform.Find("HintText");
        if (text != null)
        {
            float pop = t < 0.12f ? Mathf.Lerp(1.8f, 0.95f, t / 0.12f) : t < 0.25f ? Mathf.Lerp(0.95f, 1f, (t - 0.12f) / 0.13f) : 1f;
            text.localScale = Vector3.one * pop * close;
        }
    }

    void EndClash()
    {
        var c = clash;
        clash = null;
        Destroy(c.root);
        if (c.product == null) return;
        TakeProduct(c.winner, c.product);
        c.winner.lastTaken = null;   // 決着した商品で、すぐにまた掴み合いにならないように
        clashInputLockUntil = Time.time + 0.5f;   // 連打の続きの A を、少しのあいだ「掴む・離す」にしない(TwoPlayerShop2D.cs)
    }
}
